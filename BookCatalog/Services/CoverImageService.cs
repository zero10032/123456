using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using BookCatalog.Models;

namespace BookCatalog.Services
{
    public static class CoverImageService
    {
        public const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

        private static readonly string[] SupportedExtensions =
        {
            ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif"
        };

        public const string FileDialogFilter =
            "Изображения (*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|Все файлы (*.*)|*.*";

        private readonly record struct BitmapCacheKey(string FullPath, long LastWriteTicksUtc, int DecodeWidth);

        private static readonly ConcurrentDictionary<BitmapCacheKey, BitmapImage> BitmapCache = new();
        private const int MaxCacheEntries = 200;

        public static string DataDirectory { get; set; } =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");

        public static string CoversDirectory =>
            Path.Combine(DataDirectory, "Covers");

        public static bool IsSupportedExtension(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            string ext = Path.GetExtension(filePath);
            return SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
        }

        public static bool ValidateImageFile(string? sourcePath, out string errorMessage)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                errorMessage = "Файл изображения не выбран.";
                return false;
            }

            if (!File.Exists(sourcePath))
            {
                errorMessage = "Выбранный файл не найден.";
                return false;
            }

            if (!IsSupportedExtension(sourcePath))
            {
                errorMessage = "Поддерживаются форматы PNG, JPG, JPEG, WEBP, BMP и GIF.";
                return false;
            }

            try
            {
                var info = new FileInfo(sourcePath);
                if (info.Length == 0)
                {
                    errorMessage = "Выбранный файл пуст.";
                    return false;
                }

                if (info.Length > MaxFileSizeBytes)
                {
                    errorMessage = "Размер изображения не должен превышать 15 МБ.";
                    return false;
                }

                using var stream = new FileStream(
                    sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var decoder = BitmapDecoder.Create(
                    stream,
                    BitmapCreateOptions.DelayCreation,
                    BitmapCacheOption.None);

                if (decoder.Frames.Count == 0)
                {
                    errorMessage = "Не удалось прочитать изображение.";
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException)
            {
                errorMessage = "Файл повреждён или не является поддерживаемым изображением.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        public static string ImportCover(string sourcePath)
        {
            if (!ValidateImageFile(sourcePath, out string error))
                throw new InvalidOperationException(error);

            Directory.CreateDirectory(CoversDirectory);

            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            string fileName = $"{Guid.NewGuid():N}{ext}";
            string destinationPath = Path.Combine(CoversDirectory, fileName);

            File.Copy(sourcePath, destinationPath, overwrite: true);

            return Path.Combine("Covers", fileName).Replace('\\', '/');
        }

        public static string? ResolveFullPath(string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
                return null;

            string normalized = storedPath.Trim();

            try
            {
                if (Path.IsPathRooted(normalized))
                {
                    string abs = Path.GetFullPath(normalized);
                    return File.Exists(abs) ? abs : null;
                }

                string dataRoot = Path.GetFullPath(DataDirectory);
                string combined = Path.GetFullPath(
                    Path.Combine(dataRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));

                // Prevent path traversal outside Data directory.
                if (!combined.StartsWith(dataRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    !combined.Equals(dataRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return File.Exists(combined) ? combined : null;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsManagedCover(string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
                return false;

            string normalized = storedPath.Trim().Replace('\\', '/');
            return normalized.StartsWith("Covers/", StringComparison.OrdinalIgnoreCase) &&
                   !normalized.Contains("..", StringComparison.Ordinal);
        }

        public static void DeleteCoverIfUnused(string? storedPath, IEnumerable<Book> remainingBooks)
        {
            if (!IsManagedCover(storedPath))
                return;

            string targetNormalized = storedPath!.Trim().Replace('\\', '/');
            bool stillUsed = remainingBooks.Any(b =>
                !string.IsNullOrWhiteSpace(b.CoverImagePath) &&
                string.Equals(
                    b.CoverImagePath.Trim().Replace('\\', '/'),
                    targetNormalized,
                    StringComparison.OrdinalIgnoreCase));

            if (stillUsed)
                return;

            try
            {
                string? fullPath = ResolveFullPath(targetNormalized);
                if (fullPath != null)
                {
                    InvalidateCache(fullPath);
                    if (File.Exists(fullPath))
                        File.Delete(fullPath);
                }
            }
            catch
            {
                // Non-fatal cleanup error.
            }
        }

        public static void InvalidateCache(string fullPath)
        {
            foreach (var key in BitmapCache.Keys.Where(k =>
                         string.Equals(k.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                BitmapCache.TryRemove(key, out _);
            }
        }

        public static void ClearCache() => BitmapCache.Clear();

        public static BitmapImage? LoadBitmap(string? storedPath, int decodePixelWidth = 420)
        {
            string? fullPath = ResolveFullPath(storedPath);
            if (fullPath == null)
                return null;

            try
            {
                long ticks = File.GetLastWriteTimeUtc(fullPath).Ticks;
                var key = new BitmapCacheKey(fullPath, ticks, decodePixelWidth);

                if (BitmapCache.TryGetValue(key, out var cached))
                    return cached;

                using var stream = new FileStream(
                    fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                if (decodePixelWidth > 0)
                {
                    bitmap.DecodePixelWidth = decodePixelWidth;
                }
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();

                if (BitmapCache.Count >= MaxCacheEntries)
                    BitmapCache.Clear();

                BitmapCache[key] = bitmap;
                return bitmap;
            }
            catch
            {
                return null;
            }
        }
    }
}

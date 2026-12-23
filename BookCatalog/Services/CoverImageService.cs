using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using BookCatalog.Models;

namespace BookCatalog.Services
{
    /// <summary>
    /// Сервис управления пользовательскими изображениями обложек книг.
    /// Решает задачи:
    /// <list type="bullet">
    ///   <item>валидация расширения, размера (до 15 МБ) и фактической декодируемости файла;</item>
    ///   <item>копирование в управляемый каталог <c>Data/Covers/&lt;guid&gt;.ext</c>;</item>
    ///   <item>защита от атаки path traversal при разрешении относительных путей;</item>
    ///   <item>загрузка <see cref="BitmapImage"/> без блокировки файла на диске;</item>
    ///   <item>ограниченное кэширование декодированных миниатюр в памяти;</item>
    ///   <item>автоматическое удаление «осиротевших» файлов при удалении/замене обложки.</item>
    /// </list>
    /// </summary>
    public static class CoverImageService
    {
        /// <summary>Максимально допустимый размер загружаемого изображения (15 МБ).</summary>
        public const long MaxFileSizeBytes = 15 * 1024 * 1024;

        // Список поддерживаемых растровых форматов обложек.
        private static readonly string[] SupportedExtensions =
        {
            ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif"
        };

        /// <summary>Фильтр файлов для стандартного диалога <c>OpenFileDialog</c>.</summary>
        public const string FileDialogFilter =
            "Изображения (*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|Все файлы (*.*)|*.*";

        // Составной ключ кэша учитывает путь, дату изменения файла и ширину декодирования,
        // поэтому разные размеры (таблица 120px, карточка 360px, инспектор 540px) не конфликтуют.
        private readonly record struct BitmapCacheKey(string FullPath, long LastWriteTicksUtc, int DecodeWidth);

        // Потокобезопасный кэш замороженных (Freeze) изображений в оперативной памяти.
        private static readonly ConcurrentDictionary<BitmapCacheKey, BitmapImage> BitmapCache = new();

        // Верхняя граница записей в кэше для контроля расхода ОЗУ.
        private const int MaxCacheEntries = 200;

        /// <summary>Корневой каталог данных (синхронизируется с <c>JsonBookStorage.DataDirectory</c>).</summary>
        public static string DataDirectory { get; set; } =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");

        /// <summary>Полный путь к подкаталогу, в котором хранятся импортированные обложки.</summary>
        public static string CoversDirectory =>
            Path.Combine(DataDirectory, "Covers");

        /// <summary>
        /// Проверяет, входит ли расширение файла в перечень поддерживаемых форматов изображений.
        /// </summary>
        public static bool IsSupportedExtension(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            string ext = Path.GetExtension(filePath);
            return SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Комплексно проверяет выбранный пользователем файл изображения перед импортом:
        /// существование, расширение, ненулевой размер, лимит 15 МБ и реальную возможность декодирования.
        /// </summary>
        /// <param name="sourcePath">Путь к исходному файлу.</param>
        /// <param name="errorMessage">Локализованное описание причины отказа при возврате false.</param>
        /// <returns><c>true</c>, если файл корректен и готов к импорту.</returns>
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

                // Открываем поток в режиме совместного чтения и проверяем заголовки кадра
                // без загрузки всего изображения целиком (DelayCreation).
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
                string ext = Path.GetExtension(sourcePath);
                errorMessage = ext.Equals(".webp", StringComparison.OrdinalIgnoreCase) &&
                               (ex is NotSupportedException or FileFormatException)
                    ? "Формат WEBP не поддерживается в текущей системе. Установите расширение WebP Image Extensions или используйте PNG/JPG."
                    : "Файл повреждён или не является поддерживаемым изображением.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// Валидирует исходный файл, копирует его в <c>Data/Covers/</c> под уникальным
        /// именем GUID и возвращает переносимый относительный путь (с прямыми слешами).
        /// </summary>
        /// <param name="sourcePath">Полный путь к файлу-источнику.</param>
        /// <returns>Относительный путь вида <c>Covers/0123abcd.png</c>.</returns>
        /// <exception cref="InvalidOperationException">Если файл не прошёл проверку.</exception>
        public static string ImportCover(string sourcePath)
        {
            if (!ValidateImageFile(sourcePath, out string error))
                throw new InvalidOperationException(error);

            Directory.CreateDirectory(CoversDirectory);

            // Уникальное имя исключает перезапись файлов при одинаковых исходных именах (cover.jpg).
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            string fileName = $"{Guid.NewGuid():N}{ext}";
            string destinationPath = Path.Combine(CoversDirectory, fileName);

            File.Copy(sourcePath, destinationPath, overwrite: true);

            // Нормализуем разделитель пути к '/', чтобы JSON оставался платформонезависимым.
            return Path.Combine("Covers", fileName).Replace('\\', '/');
        }

        /// <summary>
        /// Преобразует сохранённый путь к обложке в абсолютный путь на диске
        /// с проверкой выхода за пределы директории данных (защита от path traversal).
        /// </summary>
        /// <param name="storedPath">Путь из свойства <see cref="Book.CoverImagePath"/>.</param>
        /// <returns>Полный путь к существующему файлу либо null.</returns>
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

                string dataRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(DataDirectory));
                string combined = Path.GetFullPath(
                    Path.Combine(dataRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));

                // Блокируем относительные пути вида "../../secret.png", выходящие за Data/.
                if (!combined.StartsWith(dataRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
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

        /// <summary>
        /// Определяет, принадлежит ли файл управляемой папке <c>Covers/</c>.
        /// Используется перед удалением, чтобы случайно не стереть внешний файл пользователя.
        /// </summary>
        public static bool IsManagedCover(string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
                return false;

            string normalized = storedPath.Trim().Replace('\\', '/');
            return normalized.StartsWith("Covers/", StringComparison.OrdinalIgnoreCase) &&
                   !normalized.Contains("..", StringComparison.Ordinal);
        }

        /// <summary>
        /// Удаляет файл обложки с диска и из кэша памяти, если ни одна из оставшихся
        /// книг каталога больше не ссылается на этот путь.
        /// </summary>
        /// <param name="storedPath">Путь к проверяемой обложке.</param>
        /// <param name="remainingBooks">Коллекция актуальных книг каталога.</param>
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
                    // Сначала сбрасываем кэш в памяти, затем удаляем файл с диска.
                    InvalidateCache(fullPath);
                    if (File.Exists(fullPath))
                        File.Delete(fullPath);
                }
            }
            catch
            {
                // Ошибка очистки файла не должна прерывать удаление или обновление книги.
            }
        }

        /// <summary>
        /// Удаляет все кэшированные размеры конкретного изображения по его полному пути.
        /// </summary>
        public static void InvalidateCache(string fullPath)
        {
            foreach (var key in BitmapCache.Keys.Where(k =>
                         string.Equals(k.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                BitmapCache.TryRemove(key, out _);
            }
        }

        /// <summary>Полностью очищает кэш миниатюр в памяти.</summary>
        public static void ClearCache() => BitmapCache.Clear();

        /// <summary>
        /// Загружает изображение обложки с указанной целевой шириной декодирования
        /// (экономит память при показе большого числа карточек).
        /// Использование <c>BitmapCacheOption.OnLoad</c> и <c>FileStream</c> гарантирует,
        /// что файл на диске немедленно освобождается и может быть удалён/перезаписан.
        /// </summary>
        /// <param name="storedPath">Путь к файлу обложки.</param>
        /// <param name="decodePixelWidth">Ширина декодирования в пикселях (по умолчанию 420).</param>
        /// <returns>Замороженный экземпляр <see cref="BitmapImage"/> или null при ошибке.</returns>
        public static BitmapImage? LoadBitmap(string? storedPath, int decodePixelWidth = 420)
        {
            string? fullPath = ResolveFullPath(storedPath);
            if (fullPath == null)
                return null;

            try
            {
                long ticks = File.GetLastWriteTimeUtc(fullPath).Ticks;
                var key = new BitmapCacheKey(fullPath, ticks, decodePixelWidth);

                // Быстрый возврат из памяти при повторном отображении карточки или смене вида.
                if (BitmapCache.TryGetValue(key, out var cached))
                    return cached;

                using var stream = new FileStream(
                    fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                // OnLoad копирует пиксели в память сразу, позволяя закрыть поток в конце using.
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                if (decodePixelWidth > 0)
                {
                    bitmap.DecodePixelWidth = decodePixelWidth;
                }
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                // Freeze() делает изображение потокобезопасным и ускоряет рендеринг WPF.
                bitmap.Freeze();

                // Простейшее ограничение размера кэша от неограниченного роста ОЗУ.
                if (BitmapCache.Count >= MaxCacheEntries)
                    BitmapCache.Clear();

                BitmapCache[key] = bitmap;
                return bitmap;
            }
            catch
            {
                InvalidateCache(fullPath);
                return null;
            }
        }
    }
}

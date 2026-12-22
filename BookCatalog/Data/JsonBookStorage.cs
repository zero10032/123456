using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BookCatalog.Interfaces;
using BookCatalog.Models;

namespace BookCatalog.Data
{
    public class JsonBookStorage : IBookStorage
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options;

        public string DataDirectory { get; }

        public string FilePath => _filePath;

        public JsonBookStorage(string? customFilePath = null)
        {
            _options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNameCaseInsensitive = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            if (!string.IsNullOrWhiteSpace(customFilePath))
            {
                _filePath = Path.GetFullPath(customFilePath);
                DataDirectory = Path.GetDirectoryName(_filePath)
                                ?? AppDomain.CurrentDomain.BaseDirectory;
            }
            else
            {
                DataDirectory = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Data");
                _filePath = Path.Combine(DataDirectory, "books.json");
            }

            Directory.CreateDirectory(DataDirectory);
        }

        public void Save(IEnumerable<Book> books)
        {
            Directory.CreateDirectory(DataDirectory);

            string json = JsonSerializer.Serialize(books, _options);
            string tempPath = _filePath + ".tmp";

            File.WriteAllText(tempPath, json, Encoding.UTF8);
            File.Move(tempPath, _filePath, overwrite: true);
        }

        public List<Book> Load()
        {
            if (!File.Exists(_filePath))
                return new List<Book>();

            try
            {
                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return new List<Book>();

                var loaded = JsonSerializer.Deserialize<List<Book>>(json, _options)
                             ?? new List<Book>();

                foreach (var book in loaded)
                {
                    book.Author ??= new Author();
                    book.Title ??= string.Empty;
                    book.Genre = string.IsNullOrWhiteSpace(book.Genre) ? "Другое" : book.Genre;
                    book.Description ??= string.Empty;
                    book.Rating = Math.Clamp(book.Rating, 0, 5);
                }

                return loaded;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                TryBackupCorruptedFile();
                return new List<Book>();
            }
        }

        private void TryBackupCorruptedFile()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string backupName = $"books.corrupt.{DateTime.Now:yyyyMMdd_HHmmss}.bak";
                    string backupPath = Path.Combine(DataDirectory, backupName);
                    File.Copy(_filePath, backupPath, overwrite: true);
                }
            }
            catch
            {
                // Ignore backup errors so application startup never fails.
            }
        }
    }
}

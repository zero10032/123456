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
    /// <summary>
    /// Реализация <see cref="IBookStorage"/> на основе локального файла JSON в кодировке UTF-8.
    /// Обеспечивает:
    /// <list type="bullet">
    ///   <item>читаемый формат файла с сохранением кириллицы без \uXXXX-экранирования;</item>
    ///   <item>атомарную запись через временный файл (защита от обрыва записи при сбое);</item>
    ///   <item>автоматическое резервное копирование повреждённого JSON при ошибке чтения.</item>
    /// </list>
    /// </summary>
    public class JsonBookStorage : IBookStorage
    {
        // Полный путь к основному файлу базы данных books.json.
        private readonly string _filePath;

        // Единые настройки сериализации для сохранения и загрузки.
        private readonly JsonSerializerOptions _options;

        /// <summary>
        /// Полный путь к директории данных (по умолчанию <c>&lt;BaseDirectory&gt;/Data</c>).
        /// Используется также сервисом обложек как корневой каталог для папки <c>Covers/</c>.
        /// </summary>
        public string DataDirectory { get; }

        /// <summary>
        /// Полный путь к файлу хранилища (<c>books.json</c>).
        /// </summary>
        public string FilePath => _filePath;

        /// <summary>
        /// Инициализирует JSON-хранилище и гарантирует существование директории данных.
        /// </summary>
        /// <param name="customFilePath">
        /// Необязательный пользовательский путь к файлу (удобно для модульных тестов
        /// и переносимых профилей); если не задан, используется <c>Data/books.json</c>
        /// рядом с исполняемым файлом.
        /// </param>
        public JsonBookStorage(string? customFilePath = null)
        {
            _options = new JsonSerializerOptions
            {
                // Форматированный JSON удобен для ручного просмотра и контроля версий.
                WriteIndented = true,
                // Допускаем различие регистра ключей при чтении файлов, отредактированных вручную.
                PropertyNameCaseInsensitive = true,
                // Записываем кириллические символы напрямую вместо Unicode-последовательностей \u0414.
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

            // Создаём директорию заранее, если она отсутствует (идемпотентная операция).
            Directory.CreateDirectory(DataDirectory);
        }

        /// <summary>
        /// Атомарно сохраняет коллекцию книг на диск: сначала сериализует во временный
        /// файл <c>.tmp</c>, затем заменяет основной файл операцией <see cref="File.Move(string, string, bool)"/>.
        /// Это исключает порчу <c>books.json</c> при неожиданном отключении питания или сбое.
        /// </summary>
        /// <param name="books">Коллекция книг для сериализации.</param>
        public void Save(IEnumerable<Book> books)
        {
            // На случай, если папку Data удалили во время работы приложения.
            Directory.CreateDirectory(DataDirectory);

            string json = JsonSerializer.Serialize(books, _options);
            string tempPath = _filePath + ".tmp";

            // Записываем чистый UTF-8 без BOM (стандарт RFC 8259 для JSON).
            File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            // Перезапись целевого файла в одном шаге файловой системы.
            File.Move(tempPath, _filePath, overwrite: true);
        }

        /// <summary>
        /// Загружает список книг из JSON-файла с санитизацией полей.
        /// При отсутствии файла, пустом содержимом или повреждении структуры
        /// безопасно возвращает пустой список (предварительно сохранив .bak-копию битого файла).
        /// </summary>
        /// <returns>Восстановленный список книг.</returns>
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

                // Удаляем возможные null-элементы, если JSON был отредактирован вручную (например, [null]).
                loaded.RemoveAll(b => b is null);

                // Нормализуем потенциально некорректные значения после ручной правки JSON.
                int maxYear = DateTime.Now.Year + 1;
                foreach (var book in loaded)
                {
                    book.Author ??= new Author();
                    book.Title ??= string.Empty;
                    book.Genre = string.IsNullOrWhiteSpace(book.Genre) ? "Другое" : book.Genre;
                    book.Description ??= string.Empty;
                    book.Year = book.Year < 1 ? DateTime.Now.Year : Math.Min(book.Year, maxYear);
                    book.PageCount = book.PageCount < 1 ? 1 : Math.Min(book.PageCount, 50000);
                    book.Rating = Math.Clamp(book.Rating, 0, 5);
                }

                return loaded;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                // Сохраняем повреждённый файл для возможного ручного восстановления данных.
                TryBackupCorruptedFile();
                return new List<Book>();
            }
        }

        /// <summary>
        /// Пытается создать резервную копию повреждённого файла данных с меткой времени.
        /// Ошибки внутри метода подавляются, чтобы запуск приложения не прерывался.
        /// </summary>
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
                // Игнорируем сбой резервного копирования, чтобы не заблокировать старт программы.
            }
        }
    }
}

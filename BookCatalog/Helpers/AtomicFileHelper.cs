using System.IO;
using System.Text;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Выполняет атомарную запись текстовых файлов в кодировке UTF-8 без BOM.
    /// Сначала записывает данные во временный файл <c>.tmp</c>, затем заменяет
    /// целевой файл операцией <see cref="File.Move(string, string, bool)"/>,
    /// исключая повреждение файла при сбое питания или аварийном завершении.
    /// </summary>
    public static class AtomicFileHelper
    {
        private static readonly UTF8Encoding Utf8NoBom =
            new(encoderShouldEmitUTF8Identifier: false);

        /// <summary>
        /// Атомарно сохраняет строку в указанный файл (при необходимости создаёт каталог).
        /// </summary>
        /// <param name="filePath">Полный путь к целевому файлу.</param>
        /// <param name="content">Текстовое содержимое для записи.</param>
        public static void WriteUtf8NoBom(string filePath, string content)
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = filePath + ".tmp";
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, filePath, overwrite: true);
        }
    }
}

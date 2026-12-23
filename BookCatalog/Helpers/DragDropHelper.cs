using System;
using System.IO;
using System.Windows;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Вспомогательный класс для обработки операций перетаскивания файлов (Drag &amp; Drop).
    /// Устраняет дублирование логики между главным окном (панель инспектора)
    /// и диалогом добавления/редактирования книги.
    /// </summary>
    public static class DragDropHelper
    {
        /// <summary>
        /// Извлекает путь к первому перетаскиваемому файлу, если данные события
        /// содержат список файлов и файл фактически существует на диске.
        /// </summary>
        /// <param name="e">Аргументы события DragEnter / DragOver / Drop.</param>
        /// <param name="filePath">Выходной полный путь к файлу или null при неудаче.</param>
        /// <returns><c>true</c>, если найден существующий файл; иначе <c>false</c>.</returns>
        public static bool TryGetSingleFile(DragEventArgs e, out string? filePath)
        {
            filePath = null;

            // Проверяем формат данных: принимаем только системный перенос файлов из Проводника.
            if (e?.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return false;

            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                string candidate = files[0];
                // Отсекаем пустые пути и директории (File.Exists вернёт false для папок).
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                {
                    filePath = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}

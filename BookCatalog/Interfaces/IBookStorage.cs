using System.Collections.Generic;
using BookCatalog.Models;

namespace BookCatalog.Interfaces
{
    /// <summary>
    /// Контракт слоя хранения данных (Repository / Storage-абстракция).
    /// Изолирует бизнес-логику (<see cref="Services.BookManager"/>) от конкретного
    /// способа персистенции (JSON-файл, SQLite, облачный API и т.п.), упрощая
    /// замену хранилища и модульное тестирование.
    /// </summary>
    public interface IBookStorage
    {
        /// <summary>
        /// Сохраняет переданную коллекцию книг в постоянное хранилище.
        /// </summary>
        /// <param name="books">Актуальный набор книг для записи.</param>
        void Save(IEnumerable<Book> books);

        /// <summary>
        /// Загружает сохранённый список книг из постоянного хранилища.
        /// При отсутствии данных возвращает пустой список, не выбрасывая исключение.
        /// </summary>
        /// <returns>Список восстановленных экземпляров <see cref="Book"/>.</returns>
        List<Book> Load();
    }
}

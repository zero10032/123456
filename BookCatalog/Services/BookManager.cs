using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using BookCatalog.Interfaces;
using BookCatalog.Models;

namespace BookCatalog.Services
{
    /// <summary>
    /// Центральный сервис предметной области (бизнес-логики) книжного каталога.
    /// Отвечает за:
    /// <list type="bullet">
    ///   <item>CRUD-операции над коллекцией книг с автоматической генерацией ID;</item>
    ///   <item>поиск и фильтрацию по жанру;</item>
    ///   <item>подписку на изменения свойств всех книг и автоматическое сохранение в хранилище;</item>
    ///   <item>удаление неиспользуемых файлов обложек при замене или удалении записи;</item>
    ///   <item>вычисление агрегированной статистики (всего/прочитано/страницы/прогресс/средний рейтинг).</item>
    /// </list>
    /// </summary>
    public class BookManager : INotifyPropertyChanged
    {
        /// <summary>
        /// Событие обновления вычисляемой статистики каталога для привязки в UI.
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// Базовый справочник жанров, доступных в выпадающих списках фильтрации
        /// и в окне добавления/редактирования книги.
        /// </summary>
        public static readonly IReadOnlyList<string> DefaultGenres = new[]
        {
            "Фантастика",
            "Фэнтези",
            "Детектив",
            "Роман",
            "Ужасы",
            "Классика",
            "Научпоп",
            "История",
            "Психология",
            "Биография",
            "Другое"
        };

        // Абстракция хранилища данных (внедряется через конструктор — DI).
        private readonly IBookStorage _storage;

        // Множество книг, на PropertyChanged которых сейчас оформлена подписка.
        // Защищает от повторных подписок и гарантирует корректную отписку при удалении.
        private readonly HashSet<Book> _subscribedBooks = new();

        // Флаг подавления автосохранения во время пакетного обновления полей в UpdateBook,
        // чтобы выполнить одну атомарную запись на диск вместо 8 последовательных.
        private bool _isSuppressingAutoSave;

        /// <summary>
        /// Наблюдаемая коллекция книг каталога (источник данных для представлений WPF).
        /// </summary>
        public ObservableCollection<Book> Books { get; }

        // ---------------------------------------------------------------------
        // Агрегированные статистические показатели каталога (DataContext UI)
        // ---------------------------------------------------------------------

        /// <summary>Общее количество книг в каталоге.</summary>
        public int TotalBooks => Books.Count;

        /// <summary>Количество прочитанных книг.</summary>
        public int ReadBooks => Books.Count(b => b.IsRead);

        /// <summary>Количество книг, находящихся в планах.</summary>
        public int UnreadBooks => Books.Count(b => !b.IsRead);

        /// <summary>Суммарный объём всех книг каталога в страницах.</summary>
        public int TotalPages => Books.Sum(b => b.PageCount);

        /// <summary>Количество прочитанных страниц (по книгам со статусом IsRead == true).</summary>
        public int ReadPages => Books.Where(b => b.IsRead).Sum(b => b.PageCount);

        /// <summary>Процент прочитанных книг (0–100), округлённый до целого.</summary>
        public double ProgressPercent =>
            TotalBooks == 0 ? 0 : Math.Round((double)ReadBooks / TotalBooks * 100.0, 0);

        /// <summary>Форматированная подпись процента прочтения для карточки статистики.</summary>
        public string ProgressPercentText => $"{ProgressPercent:0}%";

        /// <summary>
        /// Средний пользовательский рейтинг по оценённым книгам (Rating &gt; 0).
        /// Если оценок ещё нет, возвращает 0.
        /// </summary>
        public double AverageRating
        {
            get
            {
                var rated = Books.Where(b => b.Rating > 0).ToList();
                return rated.Count == 0 ? 0 : Math.Round(rated.Average(b => b.Rating), 1);
            }
        }

        /// <summary>Строковое представление среднего рейтинга («4.7» либо «—» при отсутствии оценок).</summary>
        public string AverageRatingText =>
            AverageRating > 0 ? $"{AverageRating:0.0}" : "—";

        /// <summary>
        /// Создаёт менеджер каталога, загружает книги из переданного хранилища
        /// и подписывается на изменения всех загруженных и будущих записей.
        /// </summary>
        /// <param name="storage">Реализация интерфейса <see cref="IBookStorage"/>.</param>
        /// <exception cref="ArgumentNullException">Если <paramref name="storage"/> равен null.</exception>
        public BookManager(IBookStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            Books = new ObservableCollection<Book>(_storage.Load());

            // Важно: подписываемся на книги, уже загруженные с диска,
            // чтобы переключение IsRead на них также вызывало автосохранение.
            foreach (var book in Books)
            {
                SubscribeToBook(book);
            }

            Books.CollectionChanged += Books_CollectionChanged;
        }

        /// <summary>
        /// Добавляет новую книгу в каталог, присваивает уникальные идентификаторы
        /// книге и автору, сохраняет состояние на диск и обновляет статистику.
        /// </summary>
        /// <param name="book">Новая книга для добавления.</param>
        /// <exception cref="ArgumentNullException">Если <paramref name="book"/> равен null.</exception>
        public void AddBook(Book book)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

            // Гарантируем уникальность Id даже после удаления промежуточных записей.
            book.Id = Books.Count == 0 ? 1 : Books.Max(b => b.Id) + 1;
            book.Author ??= new Author();

            if (book.Author.Id <= 0)
            {
                book.Author.Id = GetNextAuthorId();
            }

            Books.Add(book);
            SaveChanges();
            NotifyStatsChanged();
        }

        /// <summary>
        /// Удаляет книгу из каталога, очищает файл её обложки (если он больше
        /// никем не используется), сохраняет изменения и пересчитывает статистику.
        /// </summary>
        /// <param name="book">Удаляемая книга.</param>
        /// <exception cref="ArgumentNullException">Если <paramref name="book"/> равен null.</exception>
        public void RemoveBook(Book book)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

            string? removedCover = book.CoverImagePath;
            bool removed = Books.Remove(book);

            if (removed)
            {
                // Удаляем файл обложки только после удаления книги из коллекции,
                // чтобы проверка ссылок учитывала оставшиеся записи.
                CoverImageService.DeleteCoverIfUnused(removedCover, Books);
                SaveChanges();
                NotifyStatsChanged();
            }
        }

        /// <summary>
        /// Обновляет существующую запись каталога данными из отредактированной копии.
        /// Подавляет промежуточные автосохранения, чтобы записать JSON ровно один раз.
        /// </summary>
        /// <param name="updatedBook">Модель с новыми значениями и тем же <see cref="Book.Id"/>.</param>
        /// <exception cref="ArgumentNullException">Если <paramref name="updatedBook"/> равен null.</exception>
        public void UpdateBook(Book updatedBook)
        {
            if (updatedBook == null)
                throw new ArgumentNullException(nameof(updatedBook));

            var existingBook = Books.FirstOrDefault(b => b.Id == updatedBook.Id);
            if (existingBook == null)
                return;

            string? oldCover = existingBook.CoverImagePath;
            string? newCover = updatedBook.CoverImagePath;

            // Блокируем посимвольные записи на диск на время копирования всех полей.
            _isSuppressingAutoSave = true;
            try
            {
                existingBook.Title = updatedBook.Title;

                Author updatedAuthor = updatedBook.Author?.Clone() ?? new Author();
                if (updatedAuthor.Id <= 0)
                {
                    updatedAuthor.Id = existingBook.Author?.Id > 0
                        ? existingBook.Author.Id
                        : GetNextAuthorId();
                }
                existingBook.Author = updatedAuthor;

                existingBook.Genre = updatedBook.Genre;
                existingBook.Year = updatedBook.Year;
                existingBook.PageCount = updatedBook.PageCount;
                existingBook.IsRead = updatedBook.IsRead;
                existingBook.CoverImagePath = newCover;
                existingBook.Description = updatedBook.Description;
                existingBook.Rating = updatedBook.Rating;
            }
            finally
            {
                // Гарантированно возвращаем флаг автосохранения даже при исключении.
                _isSuppressingAutoSave = false;
            }

            // Если обложку заменили или удалили — подчищаем старый файл на диске.
            if (!string.Equals(oldCover, newCover, StringComparison.OrdinalIgnoreCase))
            {
                CoverImageService.DeleteCoverIfUnused(oldCover, Books);
            }

            SaveChanges();
            NotifyStatsChanged();
        }

        /// <summary>
        /// Быстро назначает или снимает обложку книги (используется из панели инспектора),
        /// автоматически удаляя предыдущий файл, если он больше не нужен.
        /// </summary>
        /// <param name="book">Целевая книга.</param>
        /// <param name="newRelativeCoverPath">Относительный путь к новой обложке или null для удаления.</param>
        public void SetBookCover(Book book, string? newRelativeCoverPath)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

            string? oldCover = book.CoverImagePath;
            if (string.Equals(oldCover, newRelativeCoverPath, StringComparison.OrdinalIgnoreCase))
                return;

            // Присваивание автоматически вызовет Book_PropertyChanged -> SaveChanges().
            book.CoverImagePath = newRelativeCoverPath;
            CoverImageService.DeleteCoverIfUnused(oldCover, Books);
        }

        /// <summary>
        /// Выполняет регистронезависимый поиск по названию, имени автора и описанию книги.
        /// </summary>
        /// <param name="query">Поисковый запрос.</param>
        /// <returns>Отфильтрованная последовательность книг.</returns>
        public IEnumerable<Book> SearchBooks(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return Books;

            return Books.Where(b =>
                (b.Title?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (b.Author?.FullName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (b.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        /// <summary>
        /// Фильтрует коллекцию книг по точному названию жанра (без учёта регистра).
        /// </summary>
        /// <param name="genre">Название жанра или «Все жанры».</param>
        /// <returns>Отфильтрованная последовательность книг.</returns>
        public IEnumerable<Book> FilterByGenre(string? genre)
        {
            if (string.IsNullOrWhiteSpace(genre) || genre == "Все жанры")
                return Books;

            return Books.Where(b =>
                b.Genre?.Equals(genre, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        /// <summary>
        /// Принудительно сохраняет текущее состояние каталога в хранилище.
        /// </summary>
        public void SaveChanges()
        {
            _storage.Save(Books);
        }

        /// <summary>
        /// Вычисляет следующий свободный идентификатор автора.
        /// </summary>
        private int GetNextAuthorId()
        {
            int maxId = Books
                .Select(b => b.Author?.Id ?? 0)
                .DefaultIfEmpty(0)
                .Max();
            return maxId + 1;
        }

        /// <summary>
        /// Отслеживает добавление, удаление и полную перезагрузку элементов коллекции,
        /// поддерживая актуальные подписки на <see cref="Book.PropertyChanged"/>.
        /// </summary>
        private void Books_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (var item in e.OldItems.OfType<Book>())
                {
                    UnsubscribeFromBook(item);
                }
            }

            if (e.NewItems != null)
            {
                foreach (var item in e.NewItems.OfType<Book>())
                {
                    SubscribeToBook(item);
                }
            }

            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                // При сбросе коллекции безопасно переподписываемся на все текущие элементы.
                foreach (var old in _subscribedBooks.ToList())
                {
                    UnsubscribeFromBook(old);
                }

                foreach (var current in Books)
                {
                    SubscribeToBook(current);
                }
            }

            NotifyStatsChanged();
        }

        /// <summary>Подписывается на изменения свойств книги, избегая дублирования.</summary>
        private void SubscribeToBook(Book book)
        {
            if (_subscribedBooks.Add(book))
            {
                book.PropertyChanged += Book_PropertyChanged;
            }
        }

        /// <summary>Отписывается от событий книги для предотвращения утечек памяти.</summary>
        private void UnsubscribeFromBook(Book book)
        {
            if (_subscribedBooks.Remove(book))
            {
                book.PropertyChanged -= Book_PropertyChanged;
            }
        }

        /// <summary>
        /// Реагирует на точечное изменение любого персистентного свойства книги
        /// (например, клик по чекбоксу «Прочитано» в таблице или тумблеру в инспекторе).
        /// </summary>
        private void Book_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isSuppressingAutoSave)
                return;

            // Игнорируем чисто вычисляемые свойства (StatusText, HasCover и др.),
            // чтобы не выполнять лишнюю запись файла на одно изменение.
            if (e.PropertyName is nameof(Book.Title)
                or nameof(Book.Author)
                or nameof(Book.Genre)
                or nameof(Book.Year)
                or nameof(Book.PageCount)
                or nameof(Book.IsRead)
                or nameof(Book.CoverImagePath)
                or nameof(Book.Description)
                or nameof(Book.Rating))
            {
                SaveChanges();
                NotifyStatsChanged();
            }
        }

        /// <summary>
        /// Уведомляет интерфейс об изменении всех вычисляемых KPI-показателей.
        /// </summary>
        private void NotifyStatsChanged()
        {
            OnPropertyChanged(nameof(TotalBooks));
            OnPropertyChanged(nameof(ReadBooks));
            OnPropertyChanged(nameof(UnreadBooks));
            OnPropertyChanged(nameof(TotalPages));
            OnPropertyChanged(nameof(ReadPages));
            OnPropertyChanged(nameof(ProgressPercent));
            OnPropertyChanged(nameof(ProgressPercentText));
            OnPropertyChanged(nameof(AverageRating));
            OnPropertyChanged(nameof(AverageRatingText));
        }

        /// <summary>
        /// Генерирует событие <see cref="PropertyChanged"/>.
        /// </summary>
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}

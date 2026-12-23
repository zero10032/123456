using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BookCatalog.Models
{
    /// <summary>
    /// Основная доменная модель книги в каталоге.
    /// Хранит библиографические сведения, статус прочтения, пользовательскую оценку,
    /// заметки/описание и относительный путь к файлу обложки.
    /// Реализует <see cref="INotifyPropertyChanged"/> для автоматической синхронизации
    /// всех представлений UI (карточки, таблица, инспектор, сводная статистика)
    /// и автосохранения изменений в <see cref="Services.BookManager"/>.
    /// </summary>
    public class Book : INotifyPropertyChanged
    {
        /// <summary>
        /// Событие уведомления подписчиков (UI и <see cref="Services.BookManager"/>)
        /// об изменении любого свойства книги.
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        // Внутренние поля модели (используются значения по умолчанию для защиты от null).
        private int _id;
        private string _title = string.Empty;
        private Author _author = new Author();
        private string _genre = "Другое";
        private int _year = DateTime.Now.Year;
        private int _pageCount = 1;
        private bool _isRead;
        private string? _coverImagePath;
        private string _description = string.Empty;
        private int _rating;

        /// <summary>
        /// Уникальный идентификатор книги в коллекции.
        /// Генерируется как <c>max(Id) + 1</c> при добавлении новой записи.
        /// </summary>
        public int Id
        {
            get => _id;
            set
            {
                if (_id != value)
                {
                    _id = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Название книги. Очищается от ведущих и хвостовых пробелов.
        /// </summary>
        public string Title
        {
            get => _title;
            set
            {
                string normalized = value?.Trim() ?? string.Empty;
                if (_title != normalized)
                {
                    _title = normalized;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Объект автора книги. При попытке присвоить null подставляется пустой экземпляр <see cref="Author"/>,
        /// чтобы избежать <see cref="NullReferenceException"/> при поиске и привязках.
        /// </summary>
        public Author Author
        {
            get => _author;
            set
            {
                Author normalized = value ?? new Author();
                // Сравниваем по ссылке, чтобы замена автора гарантированно обновила UI.
                if (!ReferenceEquals(_author, normalized))
                {
                    _author = normalized;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Литературный жанр книги. Если передана пустая строка — подставляется «Другое».
        /// </summary>
        public string Genre
        {
            get => _genre;
            set
            {
                string normalized = string.IsNullOrWhiteSpace(value) ? "Другое" : value.Trim();
                if (_genre != normalized)
                {
                    _genre = normalized;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Год издания книги. При изменении дополнительно обновляет <see cref="MetadataSummary"/>.
        /// </summary>
        public int Year
        {
            get => _year;
            set
            {
                if (_year != value)
                {
                    _year = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(MetadataSummary));
                }
            }
        }

        /// <summary>
        /// Объём книги в страницах. При изменении обновляет <see cref="MetadataSummary"/>.
        /// </summary>
        public int PageCount
        {
            get => _pageCount;
            set
            {
                if (_pageCount != value)
                {
                    _pageCount = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(MetadataSummary));
                }
            }
        }

        /// <summary>
        /// Признак того, что книга прочитана пользователем.
        /// При изменении обновляет текстовый статус (<see cref="StatusText"/>),
        /// статистику чтения и инициирует автоматическое сохранение в JSON.
        /// </summary>
        public bool IsRead
        {
            get => _isRead;
            set
            {
                if (_isRead != value)
                {
                    _isRead = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        /// <summary>
        /// Относительный путь к загруженной обложке внутри каталога <c>Data/</c>
        /// (например, <c>"Covers/a1b2c3d4.jpg"</c>) либо <c>null</c>, если обложка не задана.
        /// Относительный формат сохраняет переносимость каталога между машинами.
        /// </summary>
        public string? CoverImagePath
        {
            get => _coverImagePath;
            set
            {
                string? normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                if (_coverImagePath != normalized)
                {
                    _coverImagePath = normalized;
                    OnPropertyChanged();
                    // Триггер видимости: переключение между изображением обложки и заглушкой.
                    OnPropertyChanged(nameof(HasCover));
                }
            }
        }

        /// <summary>
        /// Краткая аннотация, впечатления или личные заметки читателя о книге.
        /// </summary>
        public string Description
        {
            get => _description;
            set
            {
                string normalized = value?.Trim() ?? string.Empty;
                if (_description != normalized)
                {
                    _description = normalized;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(HasDescription));
                }
            }
        }

        /// <summary>
        /// Пользовательская оценка книги в диапазоне от 0 (без оценки) до 5 звёзд.
        /// Любое значение вне диапазона автоматически ограничивается с помощью <see cref="Math.Clamp(int, int, int)"/>.
        /// </summary>
        public int Rating
        {
            get => _rating;
            set
            {
                int clamped = Math.Clamp(value, 0, 5);
                if (_rating != clamped)
                {
                    _rating = clamped;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(DisplayRating));
                    OnPropertyChanged(nameof(HasRating));
                }
            }
        }

        // ---------------------------------------------------------------------
        // Вычисляемые свойства (не сериализуются в JSON благодаря [JsonIgnore])
        // ---------------------------------------------------------------------

        /// <summary>Признак наличия пользовательской обложки у книги.</summary>
        [JsonIgnore]
        public bool HasCover => !string.IsNullOrWhiteSpace(CoverImagePath);

        /// <summary>Признак наличия непустого описания или заметок.</summary>
        [JsonIgnore]
        public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

        /// <summary>Признак того, что пользователем выставлена оценка (1–5).</summary>
        [JsonIgnore]
        public bool HasRating => Rating > 0;

        /// <summary>Текстовое представление оценки для панели инспектора.</summary>
        [JsonIgnore]
        public string DisplayRating => Rating > 0 ? $"{Rating}/5" : "Без оценки";

        /// <summary>Локализованный статус чтения для бейджей и фильтров.</summary>
        [JsonIgnore]
        public string StatusText => IsRead ? "Прочитано" : "В планах";

        /// <summary>Компактная строка метаданных для карточки (год и количество страниц).</summary>
        [JsonIgnore]
        public string MetadataSummary => $"{Year} · {PageCount} стр.";

        /// <summary>
        /// Конструктор по умолчанию для десериализатора <c>System.Text.Json</c>.
        /// </summary>
        [JsonConstructor]
        public Book()
        {
        }

        /// <summary>
        /// Создаёт полностью инициализированный экземпляр книги.
        /// </summary>
        /// <param name="id">Уникальный идентификатор книги (0 для новой записи).</param>
        /// <param name="title">Название книги.</param>
        /// <param name="author">Автор книги.</param>
        /// <param name="genre">Жанр.</param>
        /// <param name="year">Год издания.</param>
        /// <param name="pageCount">Количество страниц.</param>
        /// <param name="isRead">Отметка о прочтении.</param>
        /// <param name="coverImagePath">Относительный путь к обложке или null.</param>
        /// <param name="description">Описание или личные заметки.</param>
        /// <param name="rating">Оценка от 0 до 5.</param>
        public Book(
            int id,
            string title,
            Author author,
            string genre,
            int year,
            int pageCount,
            bool isRead = false,
            string? coverImagePath = null,
            string description = "",
            int rating = 0)
        {
            _id = id;
            _title = title?.Trim() ?? string.Empty;
            _author = author ?? new Author();
            _genre = string.IsNullOrWhiteSpace(genre) ? "Другое" : genre.Trim();
            _year = year;
            _pageCount = pageCount;
            _isRead = isRead;
            _coverImagePath = string.IsNullOrWhiteSpace(coverImagePath) ? null : coverImagePath.Trim();
            _description = description?.Trim() ?? string.Empty;
            _rating = Math.Clamp(rating, 0, 5);
        }

        /// <summary>
        /// Возвращает глубокую копию книги (включая копию объекта <see cref="Author"/>).
        /// </summary>
        public Book Clone() => new Book(
            Id,
            Title,
            Author.Clone(),
            Genre,
            Year,
            PageCount,
            IsRead,
            CoverImagePath,
            Description,
            Rating);

        /// <summary>
        /// Уведомляет подписчиков об изменении свойства.
        /// </summary>
        /// <param name="propertyName">Имя изменённого свойства (заполняется компилятором).</param>
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}

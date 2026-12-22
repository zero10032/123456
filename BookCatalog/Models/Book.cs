using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BookCatalog.Models
{
    public class Book : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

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

        public Author Author
        {
            get => _author;
            set
            {
                Author normalized = value ?? new Author();
                if (!ReferenceEquals(_author, normalized))
                {
                    _author = normalized;
                    OnPropertyChanged();
                }
            }
        }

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
                    OnPropertyChanged(nameof(HasCover));
                }
            }
        }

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

        [JsonIgnore]
        public bool HasCover => !string.IsNullOrWhiteSpace(CoverImagePath);

        [JsonIgnore]
        public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

        [JsonIgnore]
        public bool HasRating => Rating > 0;

        [JsonIgnore]
        public string DisplayRating => Rating > 0 ? $"{Rating}/5" : "Без оценки";

        [JsonIgnore]
        public string StatusText => IsRead ? "Прочитано" : "В планах";

        [JsonIgnore]
        public string MetadataSummary => $"{Year} · {PageCount} стр.";

        [JsonConstructor]
        public Book()
        {
        }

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

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}

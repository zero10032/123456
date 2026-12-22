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
    public class BookManager : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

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

        private readonly IBookStorage _storage;
        private readonly HashSet<Book> _subscribedBooks = new();
        private bool _isSuppressingAutoSave;

        public ObservableCollection<Book> Books { get; }

        public int TotalBooks => Books.Count;

        public int ReadBooks => Books.Count(b => b.IsRead);

        public int UnreadBooks => Books.Count(b => !b.IsRead);

        public int TotalPages => Books.Sum(b => b.PageCount);

        public int ReadPages => Books.Where(b => b.IsRead).Sum(b => b.PageCount);

        public double ProgressPercent =>
            TotalBooks == 0 ? 0 : Math.Round((double)ReadBooks / TotalBooks * 100.0, 0);

        public string ProgressPercentText => $"{ProgressPercent:0}%";

        public double AverageRating
        {
            get
            {
                var rated = Books.Where(b => b.Rating > 0).ToList();
                return rated.Count == 0 ? 0 : Math.Round(rated.Average(b => b.Rating), 1);
            }
        }

        public string AverageRatingText =>
            AverageRating > 0 ? $"{AverageRating:0.0}" : "—";

        public BookManager(IBookStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            Books = new ObservableCollection<Book>(_storage.Load());

            foreach (var book in Books)
            {
                SubscribeToBook(book);
            }

            Books.CollectionChanged += Books_CollectionChanged;
        }

        public void AddBook(Book book)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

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

        public void RemoveBook(Book book)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

            string? removedCover = book.CoverImagePath;
            bool removed = Books.Remove(book);

            if (removed)
            {
                CoverImageService.DeleteCoverIfUnused(removedCover, Books);
                SaveChanges();
                NotifyStatsChanged();
            }
        }

        public void UpdateBook(Book updatedBook)
        {
            if (updatedBook == null)
                throw new ArgumentNullException(nameof(updatedBook));

            var existingBook = Books.FirstOrDefault(b => b.Id == updatedBook.Id);
            if (existingBook == null)
                return;

            string? oldCover = existingBook.CoverImagePath;
            string? newCover = updatedBook.CoverImagePath;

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
                _isSuppressingAutoSave = false;
            }

            if (!string.Equals(oldCover, newCover, StringComparison.OrdinalIgnoreCase))
            {
                CoverImageService.DeleteCoverIfUnused(oldCover, Books);
            }

            SaveChanges();
            NotifyStatsChanged();
        }

        public void SetBookCover(Book book, string? newRelativeCoverPath)
        {
            if (book == null)
                throw new ArgumentNullException(nameof(book));

            string? oldCover = book.CoverImagePath;
            if (string.Equals(oldCover, newRelativeCoverPath, StringComparison.OrdinalIgnoreCase))
                return;

            book.CoverImagePath = newRelativeCoverPath;
            CoverImageService.DeleteCoverIfUnused(oldCover, Books);
        }

        public IEnumerable<Book> SearchBooks(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return Books;

            return Books.Where(b =>
                (b.Title?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (b.Author?.FullName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (b.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        public IEnumerable<Book> FilterByGenre(string? genre)
        {
            if (string.IsNullOrWhiteSpace(genre) || genre == "Все жанры")
                return Books;

            return Books.Where(b =>
                b.Genre?.Equals(genre, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        public void SaveChanges()
        {
            _storage.Save(Books);
        }

        private int GetNextAuthorId()
        {
            int maxId = Books
                .Select(b => b.Author?.Id ?? 0)
                .DefaultIfEmpty(0)
                .Max();
            return maxId + 1;
        }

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

        private void SubscribeToBook(Book book)
        {
            if (_subscribedBooks.Add(book))
            {
                book.PropertyChanged += Book_PropertyChanged;
            }
        }

        private void UnsubscribeFromBook(Book book)
        {
            if (_subscribedBooks.Remove(book))
            {
                book.PropertyChanged -= Book_PropertyChanged;
            }
        }

        private void Book_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isSuppressingAutoSave)
                return;

            // Ignore purely computed display properties to prevent redundant disk writes.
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

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}

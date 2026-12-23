using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BookCatalog.Converters;
using BookCatalog.Helpers;
using BookCatalog.Models;
using BookCatalog.Services;
using Microsoft.Win32;

namespace BookCatalog.Views
{
    /// <summary>
    /// Модальное окно создания новой книги и редактирования существующей записи.
    /// Обеспечивает загрузку обложки (диалог или Drag &amp; Drop) с отложенным импортом,
    /// живой предпросмотр однотонной заглушки по жанру, ввод рейтинга 1–5 и строгую валидацию.
    /// </summary>
    public partial class AddEditBookWindow : Window
    {
        private readonly Book? _existingBook;
        private readonly List<Button> _starButtons = new();

        private int _selectedRating;
        private string? _existingCoverPath;
        // Новый файл сохраняется только при подтверждении формы (не при выборе),
        // чтобы при нажатии «Отмена» в Data/Covers/ не оставались лишние копии.
        private string? _pendingCoverSourcePath;
        private bool _coverRemoved;

        /// <summary>
        /// Итоговый объект книги, сформированный после успешной валидации.
        /// Доступен вызывающему коду, когда <see cref="Window.ShowDialog()"/> возвращает <c>true</c>.
        /// </summary>
        public Book ResultBook { get; private set; } = null!;

        /// <summary>
        /// Создаёт окно в режиме добавления (null) или редактирования переданной книги.
        /// </summary>
        /// <param name="book">Редактируемая книга либо null для новой записи.</param>
        public AddEditBookWindow(Book? book = null)
        {
            InitializeComponent();

            _existingBook = book;

            PopulateGenres();
            BuildStarButtons();

            if (_existingBook != null)
            {
                WindowTitle.Text = "Редактирование книги";
                Title = "Редактирование книги";
                SaveButton.Content = "Сохранить изменения";

                TitleTextBox.Text = _existingBook.Title;
                FirstNameTextBox.Text = _existingBook.Author?.FirstName ?? string.Empty;
                LastNameTextBox.Text = _existingBook.Author?.LastName ?? string.Empty;
                YearTextBox.Text = _existingBook.Year.ToString();
                PageCountTextBox.Text = _existingBook.PageCount.ToString();
                DescriptionTextBox.Text = _existingBook.Description ?? string.Empty;
                IsReadCheckBox.IsChecked = _existingBook.IsRead;
                _selectedRating = Math.Clamp(_existingBook.Rating, 0, 5);
                _existingCoverPath = _existingBook.CoverImagePath;

                SelectGenre(_existingBook.Genre);
            }
            else
            {
                GenreComboBox.SelectedIndex = 0;
                YearTextBox.Text = DateTime.Now.Year.ToString();
            }

            UpdateStarVisuals();
            UpdateCoverPreview();
            UpdatePlaceholderText();

            ThemeService.Instance.ThemeChanged += OnThemeChanged;
            Closed += (_, _) => ThemeService.Instance.ThemeChanged -= OnThemeChanged;
        }

        private void OnThemeChanged(object? sender, AppTheme theme)
        {
            UpdateStarVisuals();
            UpdatePlaceholderText();
        }

        private void PopulateGenres()
        {
            GenreComboBox.Items.Clear();
            foreach (string genre in BookManager.DefaultGenres)
            {
                GenreComboBox.Items.Add(genre);
            }

            if (_existingBook != null &&
                !string.IsNullOrWhiteSpace(_existingBook.Genre) &&
                !BookManager.DefaultGenres.Contains(_existingBook.Genre, StringComparer.OrdinalIgnoreCase))
            {
                GenreComboBox.Items.Add(_existingBook.Genre);
            }
        }

        private void SelectGenre(string? genre)
        {
            if (string.IsNullOrWhiteSpace(genre))
            {
                GenreComboBox.SelectedIndex = 0;
                return;
            }

            foreach (var item in GenreComboBox.Items)
            {
                if (string.Equals(item?.ToString(), genre, StringComparison.OrdinalIgnoreCase))
                {
                    GenreComboBox.SelectedItem = item;
                    return;
                }
            }

            GenreComboBox.SelectedIndex = 0;
        }

        private void BuildStarButtons()
        {
            StarRatingPanel.Children.Clear();
            _starButtons.Clear();

            for (int i = 1; i <= 5; i++)
            {
                int starValue = i;
                var btn = new Button
                {
                    Content = "★",
                    Width = 26,
                    Height = 26,
                    FontSize = 17,
                    Padding = new Thickness(0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    Style = (Style)FindResource("IconButton"),
                    ToolTip = $"Оценка: {starValue} из 5 (повторный клик сбросит)"
                };

                btn.Click += (_, _) =>
                {
                    _selectedRating = _selectedRating == starValue ? 0 : starValue;
                    UpdateStarVisuals();
                };

                _starButtons.Add(btn);
                StarRatingPanel.Children.Add(btn);
            }
        }

        private void UpdateStarVisuals()
        {
            var activeBrush = (Brush)FindResource("RatingInkBrush");
            var emptyBrush = (Brush)FindResource("RatingEmptyBrush");

            for (int i = 0; i < _starButtons.Count; i++)
            {
                _starButtons[i].Foreground = (i + 1) <= _selectedRating ? activeBrush : emptyBrush;
            }

            RatingLabelText.Text = _selectedRating > 0 ? $"{_selectedRating}/5" : "—";
        }

        private void UpdatePlaceholderText()
        {
            string title = TitleTextBox.Text.Trim();
            string author = $"{FirstNameTextBox.Text.Trim()} {LastNameTextBox.Text.Trim()}".Trim();
            string genre = GenreComboBox.SelectedItem?.ToString() ?? "Другое";
            GenrePalette palette = GenrePalette.Get(genre, ThemeService.Instance.CurrentTheme);

            PreviewTitleText.Text = string.IsNullOrEmpty(title) ? "Название книги" : title;
            PreviewTitleText.Foreground = palette.CoverInk;
            PreviewDivider.Fill = palette.CoverInk;
            PreviewAuthorText.Text = string.IsNullOrEmpty(author) ? "Автор" : author;
            PreviewAuthorText.Foreground = palette.CoverMutedInk;
            PreviewHintText.Foreground = palette.CoverMutedInk;
            CoverDropZone.Background = palette.CoverFill;
        }

        private void UpdateCoverPreview()
        {
            string? previewSource = _coverRemoved
                ? null
                : (_pendingCoverSourcePath ?? _existingCoverPath);

            var bitmap = CoverImageService.LoadBitmap(previewSource, 480);

            if (bitmap != null)
            {
                CoverPreviewImage.Source = bitmap;
                CoverImageHost.Visibility = Visibility.Visible;
                CoverPlaceholderPanel.Visibility = Visibility.Collapsed;
                RemoveCoverButton.Visibility = Visibility.Visible;
                UploadCoverButton.Content = "Заменить обложку";
            }
            else
            {
                CoverPreviewImage.Source = null;
                CoverImageHost.Visibility = Visibility.Collapsed;
                CoverPlaceholderPanel.Visibility = Visibility.Visible;
                RemoveCoverButton.Visibility = Visibility.Collapsed;
                UploadCoverButton.Content = "Загрузить обложку";
            }
        }

        private void TrySelectCoverFile(string filePath)
        {
            if (!CoverImageService.ValidateImageFile(filePath, out string error))
            {
                ShowValidationError(error);
                return;
            }

            HideValidationError();
            _pendingCoverSourcePath = filePath;
            _coverRemoved = false;
            UpdateCoverPreview();
        }

        private void PickCoverFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Выберите обложку книги",
                Filter = CoverImageService.FileDialogFilter,
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) == true)
            {
                TrySelectCoverFile(dialog.FileName);
            }
        }

        private void ShowValidationError(string message)
        {
            ValidationText.Text = message;
            ValidationBanner.Visibility = Visibility.Visible;
        }

        private void HideValidationError()
        {
            ValidationBanner.Visibility = Visibility.Collapsed;
            ValidationText.Text = string.Empty;
        }

        private void PreviewFields_Changed(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            UpdatePlaceholderText();
            HideValidationError();
        }

        private void GenreComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            UpdatePlaceholderText();
        }

        private void UploadCoverButton_Click(object sender, RoutedEventArgs e)
            => PickCoverFile();

        private void CoverDropZone_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => PickCoverFile();

        private void RemoveCoverButton_Click(object sender, RoutedEventArgs e)
        {
            _pendingCoverSourcePath = null;
            _coverRemoved = true;
            UpdateCoverPreview();
        }

        private void CoverDropZone_DragEnter(object sender, DragEventArgs e)
        {
            if (DragDropHelper.TryGetSingleFile(e, out _))
            {
                e.Effects = DragDropEffects.Copy;
                DragOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void CoverDropZone_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropHelper.TryGetSingleFile(e, out _)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void CoverDropZone_DragLeave(object sender, DragEventArgs e)
        {
            DragOverlay.Visibility = Visibility.Collapsed;
        }

        private void CoverDropZone_Drop(object sender, DragEventArgs e)
        {
            DragOverlay.Visibility = Visibility.Collapsed;

            if (DragDropHelper.TryGetSingleFile(e, out string? filePath) && filePath != null)
            {
                TrySelectCoverFile(filePath);
            }
            e.Handled = true;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            HideValidationError();

            string title = TitleTextBox.Text.Trim();
            string firstName = FirstNameTextBox.Text.Trim();
            string lastName = LastNameTextBox.Text.Trim();
            string genre = GenreComboBox.SelectedItem?.ToString() ?? string.Empty;
            string description = DescriptionTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                ShowValidationError("Введите название книги.");
                TitleTextBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
            {
                ShowValidationError("Укажите имя и фамилию автора.");
                if (string.IsNullOrWhiteSpace(firstName))
                    FirstNameTextBox.Focus();
                else
                    LastNameTextBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(genre))
            {
                ShowValidationError("Выберите жанр книги.");
                return;
            }

            int maxYear = DateTime.Now.Year + 1;
            if (!int.TryParse(YearTextBox.Text.Trim(), out int year) || year < 1 || year > maxYear)
            {
                ShowValidationError($"Укажите корректный год издания (от 1 до {maxYear}).");
                YearTextBox.Focus();
                return;
            }

            if (!int.TryParse(PageCountTextBox.Text.Trim(), out int pageCount) || pageCount <= 0 || pageCount > 50000)
            {
                ShowValidationError("Количество страниц должно быть положительным числом (до 50 000).");
                PageCountTextBox.Focus();
                return;
            }

            string? finalCoverPath = _existingCoverPath;
            if (_coverRemoved)
            {
                finalCoverPath = null;
            }
            else if (!string.IsNullOrWhiteSpace(_pendingCoverSourcePath))
            {
                try
                {
                    finalCoverPath = CoverImageService.ImportCover(_pendingCoverSourcePath);
                }
                catch (Exception ex)
                {
                    ShowValidationError($"Не удалось загрузить обложку: {ex.Message}");
                    return;
                }
            }

            int bookId = _existingBook?.Id ?? 0;
            int authorId = _existingBook?.Author?.Id ?? 0;
            var author = new Author(authorId, firstName, lastName);

            ResultBook = new Book(
                bookId,
                title,
                author,
                genre,
                year,
                pageCount,
                IsReadCheckBox.IsChecked == true,
                finalCoverPath,
                description,
                _selectedRating);

            DialogResult = true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                e.Handled = true;
            }
        }
    }
}

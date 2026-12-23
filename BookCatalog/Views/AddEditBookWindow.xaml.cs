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
    /// Реализует:
    /// <list type="bullet">
    ///   <item>двухколоночную форму (студия обложки + библиографические поля);</item>
    ///   <item>загрузку изображения обложки через диалог выбора файла или Drag &amp; Drop;</item>
    ///   <item>живой предпросмотр постера-заглушки с цветом жанра, названием и автором;</item>
    ///   <item>интерактивный рейтинг 1–5 звёзд с возможностью сброса повторным кликом;</item>
    ///   <item>строгую проверку ввода со встроенным баннером ошибок (без системных MessageBox);</item>
    ///   <item>отложенный импорт обложки: файл копируется в <c>Data/Covers/</c> только при сохранении.</item>
    /// </list>
    /// </summary>
    public partial class AddEditBookWindow : Window
    {
        // Ссылка на редактируемую книгу (null, если открыт режим создания новой записи).
        private readonly Book? _existingBook;

        // Список кнопок интерактивного звёздного рейтинга (1..5) для перекрашивания.
        private readonly List<Button> _starButtons = new();

        // Текущая выбранная оценка пользователя (0 — без оценки).
        private int _selectedRating;

        // Относительный путь к ранее сохранённой обложке редактируемой книги.
        private string? _existingCoverPath;

        // Абсолютный путь к новому выбранному, но ещё не импортированному файлу.
        // Хранится отдельно, чтобы при нажатии «Отмена» в Data/Covers/ не оставались мусорные файлы.
        private string? _pendingCoverSourcePath;

        // Флаг явного удаления обложки пользователем.
        private bool _coverRemoved;

        /// <summary>
        /// Итоговый объект книги, сформированный после успешной валидации и нажатия «Сохранить».
        /// Доступен вызывающему окну, когда <see cref="Window.ShowDialog()"/> возвращает <c>true</c>.
        /// </summary>
        public Book ResultBook { get; private set; } = null!;

        /// <summary>
        /// Инициализирует окно в режиме создания (если <paramref name="book"/> равен null)
        /// либо редактирования переданной книги.
        /// </summary>
        /// <param name="book">Редактируемая книга или null для добавления новой.</param>
        public AddEditBookWindow(Book? book = null)
        {
            InitializeComponent();

            _existingBook = book;

            PopulateGenres();
            BuildStarButtons();

            if (_existingBook != null)
            {
                // Режим редактирования: заполняем все поля текущими данными книги.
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
                // Режим добавления: выбираем первый жанр и подставляем текущий год по умолчанию.
                GenreComboBox.SelectedIndex = 0;
                YearTextBox.Text = DateTime.Now.Year.ToString();
            }

            UpdateStarVisuals();
            UpdateCoverPreview();
            UpdatePlaceholderText();
        }

        /// <summary>
        /// Заполняет выпадающий список жанров из <see cref="BookManager.DefaultGenres"/>.
        /// Если у редактируемой книги указан нестандартный жанр, сохраняет его в списке.
        /// </summary>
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

        /// <summary>
        /// Выбирает указанный жанр в списке без учёта регистра.
        /// </summary>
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

        /// <summary>
        /// Программно формирует ряд из 5 интерактивных кнопок-звёзд для ввода оценки.
        /// Повторный клик по уже выбранной звезде сбрасывает рейтинг в 0 («Без оценки»).
        /// </summary>
        private void BuildStarButtons()
        {
            StarRatingPanel.Children.Clear();
            _starButtons.Clear();

            for (int i = 1; i <= 5; i++)
            {
                // Захватываем копию переменной цикла для корректной работы замыкания.
                int starValue = i;
                var btn = new Button
                {
                    Content = "★",
                    Width = 28,
                    Height = 28,
                    FontSize = 18,
                    Padding = new Thickness(0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    Style = (Style)FindResource("IconGlassButton"),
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

        /// <summary>
        /// Перекрашивает звёзды рейтинга и обновляет числовую подпись («4/5» или «—»).
        /// </summary>
        private void UpdateStarVisuals()
        {
            var goldBrush = (Brush)FindResource("RatingGoldBrush");
            var dimBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xB6, 0xC2, 0xD4));

            for (int i = 0; i < _starButtons.Count; i++)
            {
                _starButtons[i].Foreground = (i + 1) <= _selectedRating ? goldBrush : dimBrush;
            }

            RatingLabelText.Text = _selectedRating > 0 ? $"{_selectedRating}/5" : "—";
        }

        /// <summary>
        /// Обновляет текст и градиент заглушки обложки в реальном времени при вводе данных.
        /// </summary>
        private void UpdatePlaceholderText()
        {
            string title = TitleTextBox.Text.Trim();
            string author = $"{FirstNameTextBox.Text.Trim()} {LastNameTextBox.Text.Trim()}".Trim();
            string genre = GenreComboBox.SelectedItem?.ToString() ?? "Другое";

            PreviewTitleText.Text = string.IsNullOrEmpty(title) ? "Название книги" : title;
            PreviewAuthorText.Text = string.IsNullOrEmpty(author) ? "Автор" : author;
            CoverDropZone.Background = GenrePalette.Get(genre).PosterGradient;
        }

        /// <summary>
        /// Загружает превью выбранной или существующей обложки.
        /// Если изображение отсутствует или было снято, возвращает градиентный постер-заглушку.
        /// </summary>
        private void UpdateCoverPreview()
        {
            string? previewSource = _coverRemoved
                ? null
                : (_pendingCoverSourcePath ?? _existingCoverPath);

            var bitmap = CoverImageService.LoadBitmap(previewSource, 480);

            if (bitmap != null)
            {
                CoverPreviewImage.Source = bitmap;
                CoverPreviewImage.Visibility = Visibility.Visible;
                CoverPlaceholderPanel.Visibility = Visibility.Collapsed;
                RemoveCoverButton.Visibility = Visibility.Visible;
                UploadCoverButton.Content = "Заменить обложку";
            }
            else
            {
                CoverPreviewImage.Source = null;
                CoverPreviewImage.Visibility = Visibility.Collapsed;
                CoverPlaceholderPanel.Visibility = Visibility.Visible;
                RemoveCoverButton.Visibility = Visibility.Collapsed;
                UploadCoverButton.Content = "Загрузить обложку";
            }
        }

        /// <summary>
        /// Проверяет файл изображения перед показом превью и откладывает импорт до сохранения.
        /// </summary>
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

        /// <summary>Открывает стандартный системный диалог выбора файла обложки.</summary>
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

        /// <summary>Показывает встроенный баннер ошибки валидации.</summary>
        private void ShowValidationError(string message)
        {
            ValidationText.Text = message;
            ValidationBanner.Visibility = Visibility.Visible;
        }

        /// <summary>Скрывает баннер ошибки валидации.</summary>
        private void HideValidationError()
        {
            ValidationBanner.Visibility = Visibility.Collapsed;
            ValidationText.Text = string.Empty;
        }

        // ---------------------------------------------------------------------
        // Обработчики событий полей ввода и зоны обложки
        // ---------------------------------------------------------------------

        private void PreviewFields_Changed(object sender, TextChangedEventArgs e)
        {
            // Пропускаем вызовы во время разбора XAML (до полной загрузки окна).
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

        /// <summary>
        /// Выполняет полную валидацию формы, при необходимости импортирует выбранную обложку
        /// в каталог <c>Data/Covers/</c>, формирует <see cref="ResultBook"/> и закрывает окно
        /// с результатом <c>DialogResult = true</c>.
        /// </summary>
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

            // Разрешаем текущий год + 1 на случай предзаказанных/анонсированных изданий.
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

            // Определяем итоговый путь к обложке: снята, импортируется новая или остаётся прежняя.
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

        /// <summary>Позволяет перемещать модальное окно перетаскиванием за область заголовка.</summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        /// <summary>
        /// Закрывает окно по клавише Esc.
        /// Клавиша Enter намеренно не назначена кнопкой по умолчанию, чтобы пользователь
        /// мог свободно переносить строки в многострочном поле описания.
        /// </summary>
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

using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using BookCatalog.Data;
using BookCatalog.Helpers;
using BookCatalog.Models;
using BookCatalog.Services;
using Microsoft.Win32;

namespace BookCatalog.Views
{
    /// <summary>
    /// Главное окно приложения «Книжный каталог».
    /// Объединяет сводную статистику, поиск, фильтрацию по статусу и жанру, сортировку,
    /// два синхронизированных режима отображения (сетка карточек и таблица),
    /// панель инспектора с загрузкой обложки (включая Drag &amp; Drop) и горячие клавиши.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly BookManager _bookManager;
        private readonly ICollectionView _booksView;

        /// <summary>
        /// Инициализирует окно, подключает JSON-хранилище, настраивает общее представление
        /// <see cref="ICollectionView"/> и синхронизирует панель инспектора.
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();

            // Настраиваем системную рамку и скругление углов окна в соответствии с активной темой.
            WindowChromeHelper.ApplyChrome(this, ThemeService.Instance.IsDark);

            var storage = new JsonBookStorage();
            CoverImageService.DataDirectory = storage.DataDirectory;

            _bookManager = new BookManager(storage);
            DataContext = _bookManager;

            _booksView = CollectionViewSource.GetDefaultView(_bookManager.Books);
            _booksView.Filter = FilterBookPredicate;

            // Общий _booksView сохраняет выделение, поиск, фильтры и сортировку при смене вида.
            BooksListBox.ItemsSource = _booksView;
            BooksDataGrid.ItemsSource = _booksView;

            PopulateGenreFilter();
            ApplySort("Default");

            _booksView.CollectionChanged += (_, _) => UpdateEmptyAndStatusState();
            // Обновляем строку статуса один раз при смене количества книг, а не на каждое KPI-свойство.
            _bookManager.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(BookManager.TotalBooks))
                    UpdateEmptyAndStatusState();
            };

            if (_bookManager.Books.Count > 0)
            {
                _booksView.MoveCurrentToFirst();
            }

            UpdateInspector();
            UpdateEmptyAndStatusState();
        }

        // =====================================================================
        //  ФИЛЬТРАЦИЯ, СОРТИРОВКА И ОБНОВЛЕНИЕ СОСТОЯНИЯ
        // =====================================================================

        private void PopulateGenreFilter()
        {
            string? current = GenreComboBox.SelectedItem?.ToString();

            GenreComboBox.Items.Clear();
            GenreComboBox.Items.Add("Все жанры");

            foreach (string genre in BookManager.DefaultGenres)
            {
                GenreComboBox.Items.Add(genre);
            }

            foreach (var extra in _bookManager.Books
                         .Select(b => b.Genre)
                         .Where(g => !string.IsNullOrWhiteSpace(g) &&
                                     !BookManager.DefaultGenres.Contains(g, StringComparer.OrdinalIgnoreCase))
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(g => g))
            {
                GenreComboBox.Items.Add(extra);
            }

            if (!string.IsNullOrWhiteSpace(current) && GenreComboBox.Items.Contains(current))
            {
                GenreComboBox.SelectedItem = current;
            }
            else
            {
                GenreComboBox.SelectedIndex = 0;
            }
        }

        private bool FilterBookPredicate(object item)
        {
            if (item is not Book book)
                return false;

            string searchText = SearchTextBox?.Text?.Trim() ?? string.Empty;
            string selectedGenre = GenreComboBox?.SelectedItem?.ToString() ?? "Все жанры";

            bool matchesSearch =
                string.IsNullOrWhiteSpace(searchText) ||
                (book.Title?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (book.Author?.FullName?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (book.Description?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false);

            bool matchesGenre =
                selectedGenre == "Все жанры" ||
                (book.Genre?.Equals(selectedGenre, StringComparison.OrdinalIgnoreCase) ?? false);

            bool matchesStatus = true;
            if (FilterReadRadio?.IsChecked == true)
                matchesStatus = book.IsRead;
            else if (FilterUnreadRadio?.IsChecked == true)
                matchesStatus = !book.IsRead;

            return matchesSearch && matchesGenre && matchesStatus;
        }

        private void ApplySort(string sortKey)
        {
            if (_booksView == null)
                return;

            using (_booksView.DeferRefresh())
            {
                _booksView.SortDescriptions.Clear();

                switch (sortKey)
                {
                    case "TitleAsc":
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Title), ListSortDirection.Ascending));
                        break;
                    case "AuthorAsc":
                        _booksView.SortDescriptions.Add(new SortDescription("Author.LastName", ListSortDirection.Ascending));
                        _booksView.SortDescriptions.Add(new SortDescription("Author.FirstName", ListSortDirection.Ascending));
                        break;
                    case "YearDesc":
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Year), ListSortDirection.Descending));
                        break;
                    case "YearAsc":
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Year), ListSortDirection.Ascending));
                        break;
                    case "RatingDesc":
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Rating), ListSortDirection.Descending));
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Title), ListSortDirection.Ascending));
                        break;
                    case "PagesDesc":
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.PageCount), ListSortDirection.Descending));
                        break;
                    default:
                        _booksView.SortDescriptions.Add(new SortDescription(nameof(Book.Id), ListSortDirection.Ascending));
                        break;
                }
            }
        }

        private Book? GetSelectedBook()
        {
            if (BooksListBox?.Visibility == Visibility.Visible)
                return BooksListBox.SelectedItem as Book ?? _booksView?.CurrentItem as Book;

            return BooksDataGrid?.SelectedItem as Book ?? _booksView?.CurrentItem as Book;
        }

        private void UpdateInspector()
        {
            var selected = GetSelectedBook();

            if (selected == null)
            {
                InspectorContentPanel.DataContext = null;
                InspectorContentPanel.Visibility = Visibility.Collapsed;
                InspectorEmptyPanel.Visibility = Visibility.Visible;
                return;
            }

            InspectorContentPanel.DataContext = selected;
            InspectorEmptyPanel.Visibility = Visibility.Collapsed;
            InspectorContentPanel.Visibility = Visibility.Visible;

            var coverBitmap = CoverImageService.LoadBitmap(selected.CoverImagePath, 540);
            if (coverBitmap != null)
            {
                InspectorCoverImage.Source = coverBitmap;
                InspectorCoverImageHost.Visibility = Visibility.Visible;
                InspectorCoverPlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                InspectorCoverImage.Source = null;
                InspectorCoverImageHost.Visibility = Visibility.Collapsed;
                InspectorCoverPlaceholder.Visibility = Visibility.Visible;
            }

            InspectorUploadCoverButton.Content = selected.HasCover
                ? "Заменить обложку"
                : "Загрузить обложку";
        }

        private void UpdateEmptyAndStatusState()
        {
            if (_booksView == null || _bookManager == null || StatusCountText == null || EmptyStatePanel == null)
                return;

            int visibleCount = _booksView.Cast<object>().Count();
            int totalCount = _bookManager.TotalBooks;

            StatusCountText.Text = visibleCount == totalCount
                ? $"Показано {totalCount} {GetBookWord(totalCount)}"
                : $"Показано {visibleCount} из {totalCount} {GetBookWord(totalCount)}";

            bool isEmpty = visibleCount == 0;
            EmptyStatePanel.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;

            if (isEmpty)
            {
                if (totalCount == 0)
                {
                    EmptyStateTitle.Text = "Каталог пока пуст";
                    EmptyStateSubtitle.Text = "Добавьте первую книгу, при необходимости загрузите обложку и начните вести библиотеку.";
                    EmptyStateActionButton.Content = "Добавить книгу";
                    EmptyStateActionButton.Tag = "Add";
                }
                else
                {
                    EmptyStateTitle.Text = "Ничего не найдено";
                    EmptyStateSubtitle.Text = "Попробуйте изменить поисковый запрос или сбросить активные фильтры.";
                    EmptyStateActionButton.Content = "Сбросить фильтры";
                    EmptyStateActionButton.Tag = "Reset";
                }
            }
        }

        private static string GetBookWord(int count)
        {
            int mod100 = count % 100;
            int mod10 = count % 10;
            if (mod100 is >= 11 and <= 14) return "книг";
            if (mod10 == 1) return "книга";
            if (mod10 is >= 2 and <= 4) return "книги";
            return "книг";
        }

        private void ResetFilters()
        {
            SearchTextBox.Text = string.Empty;
            FilterAllRadio.IsChecked = true;
            GenreComboBox.SelectedIndex = 0;
            _booksView.Refresh();
        }

        private void RefreshViewAndInspector(Book? selectBook = null)
        {
            _booksView.Refresh();

            if (selectBook != null)
            {
                _booksView.MoveCurrentTo(selectBook);
                BooksListBox.SelectedItem = selectBook;
                BooksDataGrid.SelectedItem = selectBook;
                BooksListBox.ScrollIntoView(selectBook);
                BooksDataGrid.ScrollIntoView(selectBook);
            }

            UpdateInspector();
            UpdateEmptyAndStatusState();
        }

        // =====================================================================
        //  CRUD-ОПЕРАЦИИ И ОБЛОЖКИ
        // =====================================================================

        private void AddBook()
        {
            var window = new AddEditBookWindow
            {
                Owner = this
            };

            if (window.ShowDialog() == true)
            {
                try
                {
                    _bookManager.AddBook(window.ResultBook);
                }
                catch (Exception ex)
                {
                    CoverImageService.DeleteCoverIfUnused(window.ResultBook.CoverImagePath, _bookManager.Books);
                    AppDialog.ShowWarning(this, "Не удалось сохранить книгу", ex.Message);
                    return;
                }

                PopulateGenreFilter();

                // Если активные фильтры скрывают только что добавленную книгу,
                // сбрасываем их, чтобы пользователь сразу увидел новую запись.
                if (!FilterBookPredicate(window.ResultBook))
                {
                    ResetFilters();
                }

                RefreshViewAndInspector(window.ResultBook);
            }
        }

        private void EditSelectedBook()
        {
            var selected = GetSelectedBook();
            if (selected == null)
            {
                AppDialog.ShowInfo(
                    this,
                    "Книга не выбрана",
                    "Выберите книгу в каталоге, чтобы открыть окно редактирования.");
                return;
            }

            var window = new AddEditBookWindow(selected)
            {
                Owner = this
            };

            if (window.ShowDialog() == true)
            {
                try
                {
                    _bookManager.UpdateBook(window.ResultBook);
                }
                catch (Exception ex)
                {
                    CoverImageService.DeleteCoverIfUnused(window.ResultBook.CoverImagePath, _bookManager.Books);
                    AppDialog.ShowWarning(this, "Не удалось сохранить изменения", ex.Message);
                    return;
                }

                PopulateGenreFilter();

                if (FilterBookPredicate(selected))
                {
                    RefreshViewAndInspector(selected);
                }
                else
                {
                    _booksView.Refresh();
                    _booksView.MoveCurrentToFirst();
                    UpdateInspector();
                    UpdateEmptyAndStatusState();
                }
            }
        }

        private void DeleteSelectedBook()
        {
            var selected = GetSelectedBook();
            if (selected == null)
            {
                AppDialog.ShowInfo(
                    this,
                    "Книга не выбрана",
                    "Выберите книгу в каталоге, которую хотите удалить.");
                return;
            }

            bool confirmed = AppDialog.ConfirmDanger(
                this,
                "Удалить книгу?",
                $"Книга «{selected.Title}» будет удалена из каталога вместе с загруженной обложкой.",
                confirmText: "Удалить",
                cancelText: "Отмена",
                subtitle: selected.Author.FullName);

            if (confirmed)
            {
                try
                {
                    _bookManager.RemoveBook(selected);
                }
                catch (Exception ex)
                {
                    AppDialog.ShowWarning(this, "Не удалось удалить книгу", ex.Message);
                    return;
                }

                PopulateGenreFilter();
                _booksView.Refresh();
                if (_booksView.CurrentItem == null)
                {
                    _booksView.MoveCurrentToFirst();
                }
                UpdateInspector();
                UpdateEmptyAndStatusState();
            }
        }

        private void AssignCoverFromFile(Book book, string filePath)
        {
            if (!CoverImageService.ValidateImageFile(filePath, out string error))
            {
                AppDialog.ShowWarning(this, "Не удалось загрузить обложку", error);
                return;
            }

            string? relativePath = null;
            try
            {
                relativePath = CoverImageService.ImportCover(filePath);
                _bookManager.SetBookCover(book, relativePath);
                UpdateInspector();
            }
            catch (Exception ex)
            {
                // Не оставляем скопированный «осиротевший» файл обложки при ошибке записи JSON.
                if (relativePath != null)
                {
                    CoverImageService.DeleteCoverIfUnused(relativePath, _bookManager.Books);
                }
                AppDialog.ShowWarning(this, "Ошибка сохранения изображения", ex.Message);
            }
        }

        // =====================================================================
        //  ОБРАБОТЧИКИ СОБЫТИЙ ИНТЕРФЕЙСА
        // =====================================================================

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchTextBox.Text)
                ? Visibility.Collapsed
                : Visibility.Visible;

            _booksView.Refresh();
            UpdateEmptyAndStatusState();
        }

        private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
        {
            SearchTextBox.Text = string.Empty;
            SearchTextBox.Focus();
        }

        private void StatusFilter_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
                return;

            _booksView.Refresh();
            UpdateInspector();
            UpdateEmptyAndStatusState();
        }

        private void GenreComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            _booksView.Refresh();
            UpdateInspector();
            UpdateEmptyAndStatusState();
        }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            if (SortComboBox.SelectedItem is ComboBoxItem item && item.Tag is string sortKey)
            {
                ApplySort(sortKey);
            }
        }

        private void ViewMode_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
                return;

            bool showCards = CardsViewRadio.IsChecked == true;
            BooksListBox.Visibility = showCards ? Visibility.Visible : Visibility.Collapsed;
            BooksDataGrid.Visibility = showCards ? Visibility.Collapsed : Visibility.Visible;
            UpdateInspector();
        }

        private void BooksCollection_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            UpdateInspector();
        }

        private void BooksCollection_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is not DependencyObject dep)
                return;

            bool hitItem = false;
            DependencyObject? element = dep;
            while (element != null)
            {
                if (element is CheckBox or Button or System.Windows.Controls.Primitives.DataGridColumnHeader
                    or System.Windows.Controls.Primitives.ScrollBar)
                    return;

                if (element is ListBoxItem or DataGridRow)
                {
                    hitItem = true;
                    break;
                }

                // Для текстовых элементов Run/Inline используем LogicalTreeHelper.
                if (element is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D)
                    element = System.Windows.Media.VisualTreeHelper.GetParent(element);
                else
                    element = LogicalTreeHelper.GetParent(element);
            }

            if (hitItem && GetSelectedBook() != null)
            {
                EditSelectedBook();
            }
        }

        private void AddButton_Click(object sender, RoutedEventArgs e) => AddBook();

        private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelectedBook();

        private void DeleteButton_Click(object sender, RoutedEventArgs e) => DeleteSelectedBook();

        private void EmptyStateActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (EmptyStateActionButton.Tag as string == "Add")
                AddBook();
            else
                ResetFilters();
        }

        private void InspectorUploadCoverButton_Click(object sender, RoutedEventArgs e)
            => PickInspectorCover();

        private void InspectorCover_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
            => PickInspectorCover();

        private void PickInspectorCover()
        {
            var selected = GetSelectedBook();
            if (selected == null)
                return;

            var dialog = new OpenFileDialog
            {
                Title = $"Загрузить обложку для «{selected.Title}»",
                Filter = CoverImageService.FileDialogFilter,
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) == true)
            {
                AssignCoverFromFile(selected, dialog.FileName);
            }
        }

        private void InspectorRemoveCoverButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = GetSelectedBook();
            if (selected == null || !selected.HasCover)
                return;

            try
            {
                _bookManager.SetBookCover(selected, null);
                UpdateInspector();
            }
            catch (Exception ex)
            {
                AppDialog.ShowWarning(this, "Не удалось удалить обложку", ex.Message);
            }
        }

        private void InspectorCover_DragEnter(object sender, DragEventArgs e)
        {
            if (GetSelectedBook() != null && DragDropHelper.TryGetSingleFile(e, out _))
            {
                e.Effects = DragDropEffects.Copy;
                InspectorDragOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void InspectorCover_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = (GetSelectedBook() != null && DragDropHelper.TryGetSingleFile(e, out _))
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void InspectorCover_DragLeave(object sender, DragEventArgs e)
        {
            InspectorDragOverlay.Visibility = Visibility.Collapsed;
        }

        private void InspectorCover_Drop(object sender, DragEventArgs e)
        {
            InspectorDragOverlay.Visibility = Visibility.Collapsed;

            var selected = GetSelectedBook();
            if (selected != null && DragDropHelper.TryGetSingleFile(e, out string? filePath) && filePath != null)
            {
                AssignCoverFromFile(selected, filePath);
            }
            e.Handled = true;
        }

        // =====================================================================
        //  ГОРЯЧИЕ КЛАВИШИ И УПРАВЛЕНИЕ ОКНОМ
        // =====================================================================

        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            bool isCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;

            if (isCtrl && e.Key == Key.N)
            {
                AddBook();
                e.Handled = true;
                return;
            }

            if (isCtrl && e.Key == Key.F)
            {
                SearchTextBox.Focus();
                SearchTextBox.SelectAll();
                e.Handled = true;
                return;
            }

            if (Keyboard.FocusedElement is TextBox)
            {
                if (e.Key == Key.Escape && !string.IsNullOrEmpty(SearchTextBox.Text))
                {
                    SearchTextBox.Text = string.Empty;
                    e.Handled = true;
                }
                return;
            }

            // Не перехватываем Enter/Delete во время навигации по выпадающим спискам.
            if (Keyboard.FocusedElement is ComboBox or ComboBoxItem)
                return;

            if (e.Key == Key.Enter && GetSelectedBook() != null)
            {
                EditSelectedBook();
                e.Handled = true;
            }
            else if (e.Key == Key.Delete && GetSelectedBook() != null)
            {
                DeleteSelectedBook();
                e.Handled = true;
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
            => ThemeService.Instance.ToggleTheme();

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
            => WindowState = WindowState.Minimized;

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
            => ToggleMaximize();

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
            => Close();

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                RootBorder.Margin = new Thickness(7);
                MaximizeButton.ToolTip = "Восстановить";
            }
            else
            {
                RootBorder.Margin = new Thickness(0);
                MaximizeButton.ToolTip = "Развернуть";
            }
        }
    }
}

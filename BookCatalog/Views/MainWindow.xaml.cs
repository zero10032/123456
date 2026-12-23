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
    /// Объединяет:
    /// <list type="bullet">
    ///   <item>панель сводной статистики (привязана к <see cref="BookManager"/>);</item>
    ///   <item>поиск по названию, автору и описанию, фильтр по статусу и жанру, сортировку по 7 критериям;</item>
    ///   <item>два синхронизированных режима отображения: сетка карточек и таблица (<c>ICollectionView</c>);</item>
    ///   <item>правую панель инспектора с загрузкой/удалением обложки (включая Drag &amp; Drop);</item>
    ///   <item>клавиатурные сокращения (<c>Ctrl+N</c>, <c>Ctrl+F</c>, <c>Enter</c>, <c>Delete</c>, <c>Esc</c>);</item>
    ///   <item>переключатель режима системного фона окна (Аврора / Акрил / Mica).</item>
    /// </list>
    /// </summary>
    public partial class MainWindow : Window
    {
        // Менеджер доменной логики, выступающий также DataContext окна для KPI-карточек.
        private readonly BookManager _bookManager;

        // Общее представление коллекции (фильтрация, сортировка и синхронизация выбранного элемента
        // между списком карточек BooksListBox и таблицей BooksDataGrid).
        private readonly ICollectionView _booksView;

        /// <summary>
        /// Инициализирует компоненты окна, подключает хранилище JSON, настраивает
        /// привязки, фильтрацию, сортировку и первичное состояние панели инспектора.
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();

            // Подключаем системное оформление окна (на Windows 11 22H2+ включает Acrylic).
            WindowBlurHelper.ApplyGlassChrome(this, GlassBackdropMode.Acrylic);

            // Инициализируем хранилище и синхронизируем корневую папку обложек.
            var storage = new JsonBookStorage();
            CoverImageService.DataDirectory = storage.DataDirectory;

            _bookManager = new BookManager(storage);
            DataContext = _bookManager;

            // Получаем стандартный ICollectionView поверх ObservableCollection<Book>.
            _booksView = CollectionViewSource.GetDefaultView(_bookManager.Books);
            _booksView.Filter = FilterBookPredicate;

            // Оба режима отображения используют один и тот же _booksView, поэтому выделение
            // и активные фильтры/сортировка сохраняются при переключении вида.
            BooksListBox.ItemsSource = _booksView;
            BooksDataGrid.ItemsSource = _booksView;

            PopulateGenreFilter();
            ApplySort("Default");

            // Автоматически обновляем счётчик «Показано X из Y» и экран пустого состояния.
            _booksView.CollectionChanged += (_, _) => UpdateEmptyAndStatusState();
            _bookManager.PropertyChanged += (_, _) => UpdateEmptyAndStatusState();

            if (_bookManager.Books.Count > 0)
            {
                _booksView.MoveCurrentToFirst();
            }

            UpdateInspector();
            UpdateEmptyAndStatusState();
        }

        // =====================================================================
        //  ФИЛЬТРАЦИЯ, СОРТИРОВКА И ОБНОВЛЕНИЕ СОСТОЯНИЯ ИНТЕРФЕЙСА
        // =====================================================================

        /// <summary>
        /// Формирует список жанров для фильтрации: сначала «Все жанры», затем стандартный
        /// справочник, затем любые нестандартные жанры, присутствующие в загруженном JSON.
        /// </summary>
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

            // Сохраняем ранее выбранный пользователем жанр, если он по-прежнему есть в списке.
            if (!string.IsNullOrWhiteSpace(current) && GenreComboBox.Items.Contains(current))
            {
                GenreComboBox.SelectedItem = current;
            }
            else
            {
                GenreComboBox.SelectedIndex = 0;
            }
        }

        /// <summary>
        /// Предикат комплексной фильтрации <see cref="ICollectionView"/>.
        /// Одновременно применяет поисковую строку, выбранный жанр и фильтр статуса чтения.
        /// </summary>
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

        /// <summary>
        /// Применяет выбранную сортировку внутри блока <c>DeferRefresh()</c>,
        /// чтобы представление перестроилось за один проход.
        /// </summary>
        /// <param name="sortKey">Ключ сортировки из <c>Tag</c> выбранного пункта меню.</param>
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
                        // При равной оценке вторичная сортировка по названию сохраняет стабильный порядок.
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

        /// <summary>
        /// Возвращает текущую выбранную книгу из активного режима отображения (карточки или таблица).
        /// </summary>
        private Book? GetSelectedBook()
        {
            if (BooksListBox?.Visibility == Visibility.Visible)
                return BooksListBox.SelectedItem as Book ?? _booksView?.CurrentItem as Book;

            return BooksDataGrid?.SelectedItem as Book ?? _booksView?.CurrentItem as Book;
        }

        /// <summary>
        /// Синхронизирует правую панель инспектора с выбранной книгой
        /// либо показывает заглушку при отсутствии выделения.
        /// </summary>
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

            InspectorUploadCoverButton.Content = selected.HasCover
                ? "Заменить обложку"
                : "Загрузить обложку";
        }

        /// <summary>
        /// Обновляет строку статуса и контекстное пустое состояние
        /// («Каталог пока пуст» либо «Ничего не найдено»).
        /// </summary>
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
                    EmptyStateSubtitle.Text = "Добавьте первую книгу, загрузите обложку и начните вести вашу библиотеку.";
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

        /// <summary>
        /// Склоняет слово «книга» по правилам русского языка для счётчика в строке состояния.
        /// </summary>
        private static string GetBookWord(int count)
        {
            int mod100 = count % 100;
            int mod10 = count % 10;
            if (mod100 is >= 11 and <= 14) return "книг";
            if (mod10 == 1) return "книга";
            if (mod10 is >= 2 and <= 4) return "книги";
            return "книг";
        }

        /// <summary>Сбрасывает строку поиска, фильтр статуса и выбранный жанр.</summary>
        private void ResetFilters()
        {
            SearchTextBox.Text = string.Empty;
            FilterAllRadio.IsChecked = true;
            GenreComboBox.SelectedIndex = 0;
            _booksView.Refresh();
        }

        /// <summary>
        /// Обновляет представление, при необходимости выделяет и прокручивает к целевой книге
        /// в обоих режимах отображения, затем синхронизирует инспектор и строку состояния.
        /// </summary>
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
        //  CRUD-ОПЕРАЦИИ И УПРАВЛЕНИЕ ОБЛОЖКАМИ
        // =====================================================================

        /// <summary>Открывает окно добавления новой книги и сохраняет результат.</summary>
        private void AddBook()
        {
            var window = new AddEditBookWindow
            {
                Owner = this
            };

            if (window.ShowDialog() == true)
            {
                _bookManager.AddBook(window.ResultBook);
                PopulateGenreFilter();
                RefreshViewAndInspector(window.ResultBook);
            }
        }

        /// <summary>Открывает окно редактирования для текущей выбранной книги.</summary>
        private void EditSelectedBook()
        {
            var selected = GetSelectedBook();
            if (selected == null)
            {
                GlassMessageDialog.ShowInfo(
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
                _bookManager.UpdateBook(window.ResultBook);
                PopulateGenreFilter();
                RefreshViewAndInspector(selected);
            }
        }

        /// <summary>Запрашивает подтверждение и удаляет выбранную книгу вместе с её обложкой.</summary>
        private void DeleteSelectedBook()
        {
            var selected = GetSelectedBook();
            if (selected == null)
            {
                GlassMessageDialog.ShowInfo(
                    this,
                    "Книга не выбрана",
                    "Выберите книгу в каталоге, которую хотите удалить.");
                return;
            }

            bool confirmed = GlassMessageDialog.ConfirmDanger(
                this,
                "Удалить книгу?",
                $"Книга «{selected.Title}» будет удалена из каталога вместе с загруженной обложкой.",
                confirmText: "Удалить",
                cancelText: "Отмена",
                subtitle: selected.Author.FullName);

            if (confirmed)
            {
                _bookManager.RemoveBook(selected);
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

        /// <summary>
        /// Валидирует, импортирует в <c>Data/Covers/</c> и привязывает обложку к книге
        /// (используется при загрузке через инспектор или Drag &amp; Drop).
        /// </summary>
        private void AssignCoverFromFile(Book book, string filePath)
        {
            if (!CoverImageService.ValidateImageFile(filePath, out string error))
            {
                GlassMessageDialog.ShowWarning(this, "Не удалось загрузить обложку", error);
                return;
            }

            try
            {
                string relativePath = CoverImageService.ImportCover(filePath);
                _bookManager.SetBookCover(book, relativePath);
                UpdateInspector();
            }
            catch (Exception ex)
            {
                GlassMessageDialog.ShowWarning(this, "Ошибка сохранения изображения", ex.Message);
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

        /// <summary>
        /// Открывает редактирование по двойному клику по карточке или строке таблицы,
        /// игнорируя двойной клик по интерактивным элементам (<see cref="CheckBox"/>, <see cref="Button"/>).
        /// </summary>
        private void BooksCollection_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject dep)
            {
                DependencyObject? element = dep;
                while (element != null)
                {
                    if (element is CheckBox or Button)
                        return;

                    // Для Run/текстовых элементов логического дерева VisualTreeHelper.GetParent
                    // бросает InvalidOperationException, поэтому разделяем ветки обхода.
                    if (element is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D)
                        element = System.Windows.Media.VisualTreeHelper.GetParent(element);
                    else
                        element = LogicalTreeHelper.GetParent(element);
                }
            }

            if (GetSelectedBook() != null)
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

        // Загрузка, удаление и Drag & Drop обложки прямо в панели инспектора.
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

            _bookManager.SetBookCover(selected, null);
            UpdateInspector();
        }

        /// <summary>
        /// Переключает системный режим подложки главного окна и прозрачность фонового слоя.
        /// </summary>
        private void BackdropMode_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
                return;

            if (BackdropAuroraRadio.IsChecked == true)
            {
                WindowBlurHelper.SetBackdropMode(this, GlassBackdropMode.None);
                AuroraBackdropLayer.Opacity = 1.0;
            }
            else if (BackdropMicaRadio.IsChecked == true)
            {
                WindowBlurHelper.SetBackdropMode(this, GlassBackdropMode.Mica);
                AuroraBackdropLayer.Opacity = 0.72;
            }
            else
            {
                WindowBlurHelper.SetBackdropMode(this, GlassBackdropMode.Acrylic);
                AuroraBackdropLayer.Opacity = 0.80;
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
        //  КЛАВИАТУРНЫЕ СОКРАЩЕНИЯ И УПРАВЛЕНИЕ ОКНОМ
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

            // Когда фокус находится в поле поиска, не перехватываем Enter/Delete,
            // но разрешаем быстро сбросить поисковый запрос клавишей Esc.
            if (Keyboard.FocusedElement is TextBox)
            {
                if (e.Key == Key.Escape && !string.IsNullOrEmpty(SearchTextBox.Text))
                {
                    SearchTextBox.Text = string.Empty;
                    e.Handled = true;
                }
                return;
            }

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

        /// <summary>Перетаскивание окна или разворачивание по двойному клику по заголовку.</summary>
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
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

        /// <summary>
        /// Компенсирует выход рамки за край экрана в развёрнутом состоянии
        /// (стандартная особенность Windows при использовании <c>WindowChrome</c>).
        /// </summary>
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

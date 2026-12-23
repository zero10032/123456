using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Присоединяемые свойства (Attached Properties) для построения эффекта матового
    /// размытия подложки за панелями <see cref="Border"/> с использованием стандартных средств WPF.
    /// <para>
    /// Принцип работы: <see cref="VisualBrush"/> проецирует только выделенный соседний
    /// фоновый слой (<see cref="BackdropSourceProperty"/>), а не родительский контейнер,
    /// что полностью исключает бесконечную рекурсию отрисовки. Размытие (<c>BlurEffect</c>)
    /// применяется к отдельному нижнему слою, благодаря чему текст и элементы управления
    /// сверху сохраняют максимальную чёткость ClearType.
    /// </para>
    /// </summary>
    public static class GlassBackdropHelper
    {
        /// <summary>
        /// Визуальный элемент-источник фона, который проецируется под панель.
        /// </summary>
        public static readonly DependencyProperty BackdropSourceProperty =
            DependencyProperty.RegisterAttached(
                "BackdropSource",
                typeof(Visual),
                typeof(GlassBackdropHelper),
                new PropertyMetadata(null, OnBackdropPropertyChanged));

        /// <summary>
        /// Целевой элемент, координаты которого задают вырезаемый прямоугольник (<c>Viewbox</c>) фона.
        /// Если не указан, используются координаты самого <see cref="Border"/>.
        /// </summary>
        public static readonly DependencyProperty TargetElementProperty =
            DependencyProperty.RegisterAttached(
                "TargetElement",
                typeof(FrameworkElement),
                typeof(GlassBackdropHelper),
                new PropertyMetadata(null, OnBackdropPropertyChanged));

        /// <summary>Задаёт источник фона для элемента.</summary>
        public static void SetBackdropSource(DependencyObject element, Visual? value)
            => element.SetValue(BackdropSourceProperty, value);

        /// <summary>Возвращает источник фона для элемента.</summary>
        public static Visual? GetBackdropSource(DependencyObject element)
            => (Visual?)element.GetValue(BackdropSourceProperty);

        /// <summary>Задаёт целевой элемент позиционирования проекции.</summary>
        public static void SetTargetElement(DependencyObject element, FrameworkElement? value)
            => element.SetValue(TargetElementProperty, value);

        /// <summary>Возвращает целевой элемент позиционирования проекции.</summary>
        public static FrameworkElement? GetTargetElement(DependencyObject element)
            => (FrameworkElement?)element.GetValue(TargetElementProperty);

        /// <summary>
        /// Переподписывается на события жизненного цикла и компоновки целевого <see cref="Border"/>.
        /// </summary>
        private static void OnBackdropPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Border host)
                return;

            // Сначала снимаем старые подписки, чтобы избежать дублирования при смене свойств.
            host.Loaded -= Host_Loaded;
            host.Unloaded -= Host_Unloaded;
            host.SizeChanged -= Host_SizeChanged;
            host.LayoutUpdated -= Host_LayoutUpdated;

            host.Loaded += Host_Loaded;
            host.Unloaded += Host_Unloaded;
            host.SizeChanged += Host_SizeChanged;
            host.LayoutUpdated += Host_LayoutUpdated;

            UpdateVisualBrush(host);
        }

        private static void Host_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Border host)
                UpdateVisualBrush(host);
        }

        /// <summary>
        /// Освобождает подписки при выгрузке элемента из визуального дерева,
        /// предотвращая утечки памяти и лишние расчёты координат.
        /// </summary>
        private static void Host_Unloaded(object sender, RoutedEventArgs e)
        {
            if (sender is Border host)
            {
                host.LayoutUpdated -= Host_LayoutUpdated;
                host.SizeChanged -= Host_SizeChanged;
            }
        }

        private static void Host_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is Border host)
                UpdateVisualBrush(host);
        }

        private static void Host_LayoutUpdated(object? sender, EventArgs e)
        {
            if (sender is Border host && host.IsLoaded && host.IsVisible)
                UpdateVisualBrush(host);
        }

        /// <summary>
        /// Пересчитывает координаты панели относительно фонового слоя и обновляет
        /// свойство <see cref="VisualBrush.Viewbox"/>.
        /// </summary>
        private static void UpdateVisualBrush(Border host)
        {
            try
            {
                if (GetBackdropSource(host) is not FrameworkElement source || !source.IsLoaded || !host.IsLoaded)
                    return;

                // Пропускаем проход до завершения первичной компоновки размеров.
                if (source.ActualWidth <= 0 || source.ActualHeight <= 0 ||
                    host.ActualWidth <= 0 || host.ActualHeight <= 0)
                    return;

                FrameworkElement target = GetTargetElement(host) ?? host;
                GeneralTransform transform = target.TransformToVisual(source);
                Point topLeft = transform.Transform(new Point(0, 0));

                Rect viewbox = new Rect(
                    topLeft.X,
                    topLeft.Y,
                    target.ActualWidth,
                    target.ActualHeight);

                // Повторно используем уже созданную кисть, чтобы не нагружать GC и конвейер отрисовки.
                if (host.Background is VisualBrush existingBrush && ReferenceEquals(existingBrush.Visual, source))
                {
                    if (!AreClose(existingBrush.Viewbox, viewbox))
                        existingBrush.Viewbox = viewbox;
                }
                else
                {
                    host.Background = new VisualBrush(source)
                    {
                        ViewboxUnits = BrushMappingMode.Absolute,
                        Viewbox = viewbox,
                        Stretch = Stretch.Fill,
                        AlignmentX = AlignmentX.Left,
                        AlignmentY = AlignmentY.Top,
                        TileMode = TileMode.None
                    };
                }
            }
            catch (InvalidOperationException)
            {
                // Может возникнуть кратковременно, когда элементы временно отключены от общего дерева.
            }
        }

        /// <summary>
        /// Сравнивает два прямоугольника с допуском 0.5 px, чтобы исключить лишние
        /// обновления кисти из-за субпиксельного округления.
        /// </summary>
        private static bool AreClose(Rect a, Rect b)
        {
            const double eps = 0.5;
            return Math.Abs(a.X - b.X) < eps &&
                   Math.Abs(a.Y - b.Y) < eps &&
                   Math.Abs(a.Width - b.Width) < eps &&
                   Math.Abs(a.Height - b.Height) < eps;
        }
    }
}

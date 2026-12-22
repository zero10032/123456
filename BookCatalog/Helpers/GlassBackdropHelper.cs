using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Attaches a GPU-accelerated frosted glass blur behind a Border by sampling
    /// a dedicated sibling backdrop Visual (never the parent container itself, preventing
    /// VisualBrush recursion). Keeps foreground text and controls crisp ClearType.
    /// </summary>
    public static class GlassBackdropHelper
    {
        public static readonly DependencyProperty BackdropSourceProperty =
            DependencyProperty.RegisterAttached(
                "BackdropSource",
                typeof(Visual),
                typeof(GlassBackdropHelper),
                new PropertyMetadata(null, OnBackdropPropertyChanged));

        public static readonly DependencyProperty TargetElementProperty =
            DependencyProperty.RegisterAttached(
                "TargetElement",
                typeof(FrameworkElement),
                typeof(GlassBackdropHelper),
                new PropertyMetadata(null, OnBackdropPropertyChanged));

        public static void SetBackdropSource(DependencyObject element, Visual? value)
            => element.SetValue(BackdropSourceProperty, value);

        public static Visual? GetBackdropSource(DependencyObject element)
            => (Visual?)element.GetValue(BackdropSourceProperty);

        public static void SetTargetElement(DependencyObject element, FrameworkElement? value)
            => element.SetValue(TargetElementProperty, value);

        public static FrameworkElement? GetTargetElement(DependencyObject element)
            => (FrameworkElement?)element.GetValue(TargetElementProperty);

        private static void OnBackdropPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Border host)
                return;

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

        private static void UpdateVisualBrush(Border host)
        {
            try
            {
                if (GetBackdropSource(host) is not FrameworkElement source || !source.IsLoaded || !host.IsLoaded)
                    return;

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
                // Visuals are temporarily detached from the same presentation source.
            }
        }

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

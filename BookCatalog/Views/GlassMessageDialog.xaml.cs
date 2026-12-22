using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BookCatalog.Views
{
    public enum GlassDialogKind
    {
        Info,
        Warning,
        Confirm,
        DangerConfirm
    }

    public partial class GlassMessageDialog : Window
    {
        private static readonly SolidColorBrush WarningFg = Freeze(0xFF, 0xFC, 0xD3, 0x4D);
        private static readonly SolidColorBrush WarningBg = Freeze(0x28, 0xF5, 0x9E, 0x0B);
        private static readonly SolidColorBrush WarningBorder = Freeze(0x66, 0xFC, 0xD3, 0x4D);

        private static readonly SolidColorBrush DangerFg = Freeze(0xFF, 0xFC, 0xA5, 0xA5);
        private static readonly SolidColorBrush DangerBg = Freeze(0x2B, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush DangerBorder = Freeze(0x70, 0xFC, 0xA5, 0xA5);

        private static readonly SolidColorBrush ConfirmFg = Freeze(0xFF, 0x7D, 0xD3, 0xFC);

        private readonly bool _hasCancel;

        public GlassMessageDialog(
            string title,
            string message,
            GlassDialogKind kind = GlassDialogKind.Info,
            string? confirmText = null,
            string? cancelText = null,
            string? subtitle = null)
        {
            InitializeComponent();

            Title = title;
            DialogTitleText.Text = title;
            MessageText.Text = message;

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                DialogSubtitleText.Text = subtitle;
                DialogSubtitleText.Visibility = Visibility.Visible;
            }

            _hasCancel = kind is GlassDialogKind.Confirm or GlassDialogKind.DangerConfirm;
            CancelButton.Visibility = _hasCancel ? Visibility.Visible : Visibility.Collapsed;
            CancelButton.Content = cancelText ?? "Отмена";

            switch (kind)
            {
                case GlassDialogKind.Warning:
                    IconText.Text = "!";
                    IconText.Foreground = WarningFg;
                    IconBadge.Background = WarningBg;
                    IconBadge.BorderBrush = WarningBorder;
                    ConfirmButton.Content = confirmText ?? "Понятно";
                    break;

                case GlassDialogKind.DangerConfirm:
                    IconText.Text = "!";
                    IconText.Foreground = DangerFg;
                    IconBadge.Background = DangerBg;
                    IconBadge.BorderBrush = DangerBorder;
                    ConfirmButton.Style = (Style)FindResource("DangerGlassButton");
                    ConfirmButton.Content = confirmText ?? "Удалить";
                    break;

                case GlassDialogKind.Confirm:
                    IconText.Text = "?";
                    IconText.Foreground = ConfirmFg;
                    ConfirmButton.Content = confirmText ?? "Подтвердить";
                    break;

                default:
                    IconText.Text = "i";
                    ConfirmButton.Content = confirmText ?? "Понятно";
                    break;
            }
        }

        private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        public static void ShowInfo(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new GlassMessageDialog(title, message, GlassDialogKind.Info, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        public static void ShowWarning(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new GlassMessageDialog(title, message, GlassDialogKind.Warning, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        public static bool ConfirmDanger(
            Window? owner,
            string title,
            string message,
            string confirmText = "Удалить",
            string cancelText = "Отмена",
            string? subtitle = null)
        {
            var dialog = new GlassMessageDialog(
                title,
                message,
                GlassDialogKind.DangerConfirm,
                confirmText,
                cancelText,
                subtitle)
            {
                Owner = owner
            };
            return dialog.ShowDialog() == true;
        }

        private void ConfirmButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                DialogResult = true;
                e.Handled = true;
            }
        }
    }
}

using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BookCatalog.Views
{
    /// <summary>
    /// Тип модального диалогового окна, определяющий иконку, акцентные цвета,
    /// видимость кнопки «Отмена» и стиль кнопки подтверждения.
    /// </summary>
    public enum GlassDialogKind
    {
        /// <summary>Информационное сообщение с одной кнопкой подтверждения.</summary>
        Info,
        /// <summary>Предупреждение об ошибке или некорректном вводе.</summary>
        Warning,
        /// <summary>Обычный запрос подтверждения действия.</summary>
        Confirm,
        /// <summary>Подтверждение потенциально опасного действия (например, удаления книги).</summary>
        DangerConfirm
    }

    /// <summary>
    /// Собственное модальное диалоговое окно приложения, заменяющее системный <c>MessageBox</c>.
    /// Обеспечивает единый визуальный стиль, поддержку перетаскивания за заголовок,
    /// клавиши <c>Enter</c>/<c>Esc</c> и переиспользование замороженных кистей без лишних аллокаций.
    /// </summary>
    public partial class GlassMessageDialog : Window
    {
        // Статические замороженные (Freeze) кисти: создаются один раз и переиспользуются
        // при каждом открытии диалога, снижая нагрузку на сборщик мусора.
        private static readonly SolidColorBrush WarningFg = Freeze(0xFF, 0xFC, 0xD3, 0x4D);
        private static readonly SolidColorBrush WarningBg = Freeze(0x28, 0xF5, 0x9E, 0x0B);
        private static readonly SolidColorBrush WarningBorder = Freeze(0x66, 0xFC, 0xD3, 0x4D);

        private static readonly SolidColorBrush DangerFg = Freeze(0xFF, 0xFC, 0xA5, 0xA5);
        private static readonly SolidColorBrush DangerBg = Freeze(0x2B, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush DangerBorder = Freeze(0x70, 0xFC, 0xA5, 0xA5);

        private static readonly SolidColorBrush ConfirmFg = Freeze(0xFF, 0x7D, 0xD3, 0xFC);

        // Признак наличия кнопки отмены (зависит от типа диалога).
        private readonly bool _hasCancel;

        /// <summary>
        /// Инициализирует и настраивает внешний вид диалогового окна.
        /// </summary>
        /// <param name="title">Заголовок диалога.</param>
        /// <param name="message">Основной текст сообщения.</param>
        /// <param name="kind">Тип диалога (<see cref="GlassDialogKind"/>).</param>
        /// <param name="confirmText">Необязательный текст кнопки подтверждения.</param>
        /// <param name="cancelText">Необязательный текст кнопки отмены.</param>
        /// <param name="subtitle">Необязательный подзаголовок (например, имя автора при удалении).</param>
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

            // Подзаголовок отображается только если он фактически передан.
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                DialogSubtitleText.Text = subtitle;
                DialogSubtitleText.Visibility = Visibility.Visible;
            }

            _hasCancel = kind is GlassDialogKind.Confirm or GlassDialogKind.DangerConfirm;
            CancelButton.Visibility = _hasCancel ? Visibility.Visible : Visibility.Collapsed;
            CancelButton.Content = cancelText ?? "Отмена";

            // Подбираем пиктограмму, цветовую палитру и стиль кнопки согласно типу события.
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

        /// <summary>Создаёт и замораживает неизменяемую сплошную кисть.</summary>
        private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        /// <summary>Отображает информационное окно с кнопкой «Понятно».</summary>
        public static void ShowInfo(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new GlassMessageDialog(title, message, GlassDialogKind.Info, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        /// <summary>Отображает окно предупреждения или сообщения об ошибке.</summary>
        public static void ShowWarning(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new GlassMessageDialog(title, message, GlassDialogKind.Warning, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        /// <summary>
        /// Отображает окно подтверждения необратимой операции (например, удаления записи).
        /// </summary>
        /// <returns><c>true</c>, если пользователь подтвердил действие; иначе <c>false</c>.</returns>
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

        /// <summary>Позволяет перетаскивать безрамочное окно за область заголовка.</summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        /// <summary>Поддержка клавиатурного управления: Enter — подтвердить, Esc — отмена.</summary>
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

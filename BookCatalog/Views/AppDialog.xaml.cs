using System.Windows;
using System.Windows.Input;

namespace BookCatalog.Views
{
    /// <summary>
    /// Тип модального диалогового окна, определяющий набор кнопок и стиль подтверждения.
    /// </summary>
    public enum AppDialogKind
    {
        /// <summary>Информационное сообщение с одной кнопкой подтверждения.</summary>
        Info,
        /// <summary>Предупреждение об ошибке или некорректном вводе.</summary>
        Warning,
        /// <summary>Запрос подтверждения обычного действия.</summary>
        Confirm,
        /// <summary>Подтверждение потенциально опасного действия (удаления книги).</summary>
        DangerConfirm
    }

    /// <summary>
    /// Стилизованное модальное окно уведомлений и подтверждений, заменяющее системный <c>MessageBox</c>.
    /// Поддерживает перетаскивание за заголовок и управление клавишами <c>Enter</c>/<c>Esc</c>.
    /// </summary>
    public partial class AppDialog : Window
    {
        /// <summary>
        /// Инициализирует и настраивает содержание и кнопки диалога.
        /// </summary>
        /// <param name="title">Заголовок окна.</param>
        /// <param name="message">Основной текст сообщения.</param>
        /// <param name="kind">Тип диалога (<see cref="AppDialogKind"/>).</param>
        /// <param name="confirmText">Текст кнопки подтверждения.</param>
        /// <param name="cancelText">Текст кнопки отмены.</param>
        /// <param name="subtitle">Необязательный подзаголовок (например, автор удаляемой книги).</param>
        public AppDialog(
            string title,
            string message,
            AppDialogKind kind = AppDialogKind.Info,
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

            bool hasCancel = kind is AppDialogKind.Confirm or AppDialogKind.DangerConfirm;
            CancelButton.Visibility = hasCancel ? Visibility.Visible : Visibility.Collapsed;
            CancelButton.Content = cancelText ?? "Отмена";
            CancelButton.IsCancel = hasCancel;
            // На опасных операциях (удаление) Enter не должен срабатывать вслепую —
            // пользователь должен явно нажать кнопку или перевести фокус на «Удалить».
            ConfirmButton.IsDefault = kind != AppDialogKind.DangerConfirm;

            switch (kind)
            {
                case AppDialogKind.DangerConfirm:
                    ConfirmButton.Style = (Style)FindResource("DangerButton");
                    ConfirmButton.Content = confirmText ?? "Удалить";
                    break;

                case AppDialogKind.Confirm:
                    ConfirmButton.Content = confirmText ?? "Подтвердить";
                    break;

                default:
                    ConfirmButton.Content = confirmText ?? "Понятно";
                    break;
            }
        }

        /// <summary>Отображает информационное окно с одной кнопкой.</summary>
        public static void ShowInfo(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new AppDialog(title, message, AppDialogKind.Info, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        /// <summary>Отображает предупреждение или диагностическое сообщение об ошибке.</summary>
        public static void ShowWarning(Window? owner, string title, string message, string? subtitle = null)
        {
            var dialog = new AppDialog(title, message, AppDialogKind.Warning, subtitle: subtitle)
            {
                Owner = owner
            };
            dialog.ShowDialog();
        }

        /// <summary>
        /// Отображает запрос подтверждения удаления или другого необратимого действия.
        /// </summary>
        /// <returns><c>true</c>, если пользователь подтвердил операцию; иначе <c>false</c>.</returns>
        public static bool ConfirmDanger(
            Window? owner,
            string title,
            string message,
            string confirmText = "Удалить",
            string cancelText = "Отмена",
            string? subtitle = null)
        {
            var dialog = new AppDialog(
                title,
                message,
                AppDialogKind.DangerConfirm,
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


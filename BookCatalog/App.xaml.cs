using System.Windows;
using System.Windows.Threading;
using BookCatalog.Views;

namespace BookCatalog
{
    /// <summary>
    /// Точка входа WPF-приложения «Книжный каталог».
    /// Инициализирует глобальные ресурсы темы (через App.xaml), запускает
    /// главное окно (StartupUri="Views/MainWindow.xaml") и обеспечивает
    /// централизованный перехват необработанных исключений UI-потока.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// Глобальный обработчик исключений, не перехваченных в коде окон и сервисов.
        /// Предотвращает аварийное завершение приложения и выводит пользователю
        /// понятное диагностическое сообщение.
        /// </summary>
        /// <param name="sender">Источник события (экземпляр приложения).</param>
        /// <param name="e">Аргументы события с объектом исключения и флагом обработки.</param>
        private void Application_DispatcherUnhandledException(
            object sender,
            DispatcherUnhandledExceptionEventArgs e)
        {
            // Помечаем исключение как обработанное, чтобы процесс не упал немедленно.
            e.Handled = true;

            try
            {
                // Назначаем окно-владелец только если главное окно уже отображается,
                // иначе WPF выбросит InvalidOperationException при установке Owner.
                Window? owner = Current?.MainWindow?.IsVisible == true
                    ? Current.MainWindow
                    : null;

                // Отображаем стилизованный диалог приложения с типом исключения в подзаголовке.
                GlassMessageDialog.ShowWarning(
                    owner,
                    "Непредвиденная ошибка",
                    e.Exception.Message,
                    subtitle: e.Exception.GetType().Name);
            }
            catch
            {
                // Резервный системный MessageBox на случай, если ошибка возникла
                // до загрузки словарей ресурсов или при сбое самого диалогового окна.
                MessageBox.Show(
                    e.Exception.Message,
                    "Книжный каталог — Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}

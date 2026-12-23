using System.Windows;
using System.Windows.Threading;
using BookCatalog.Views;

namespace BookCatalog
{
    /// <summary>
    /// Точка входа WPF-приложения «Книжный каталог».
    /// Подключает светлую тему оформления (Themes/LightTheme.xaml), запускает
    /// главное окно (StartupUri="Views/MainWindow.xaml") и обеспечивает
    /// централизованный перехват необработанных исключений UI-потока.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// Глобальный обработчик исключений UI-потока. Предотвращает аварийное
        /// завершение программы и показывает понятное диагностическое сообщение.
        /// </summary>
        /// <param name="sender">Источник события (экземпляр приложения).</param>
        /// <param name="e">Аргументы события с объектом исключения и флагом обработки.</param>
        private void Application_DispatcherUnhandledException(
            object sender,
            DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;

            try
            {
                // Назначаем владельца только когда главное окно уже отображается.
                Window? owner = Current?.MainWindow?.IsVisible == true
                    ? Current.MainWindow
                    : null;

                AppDialog.ShowWarning(
                    owner,
                    "Непредвиденная ошибка",
                    e.Exception.Message,
                    subtitle: e.Exception.GetType().Name);
            }
            catch
            {
                // Резервный системный диалог на случай сбоя до загрузки словарей ресурсов.
                MessageBox.Show(
                    e.Exception.Message,
                    "Книжный каталог — Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BookCatalog.Services;
using BookCatalog.Views;

namespace BookCatalog
{
    /// <summary>
    /// Точка входа WPF-приложения «Книжный каталог».
    /// Инициализирует сохранённую тему оформления до показа главного окна
    /// и обеспечивает централизованный перехват необработанных исключений UI-потока.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// Загружает пользовательскую тему (светлую или тёмную) до создания <c>MainWindow</c>,
        /// чтобы исключить кратковременную вспышку неверной темы при запуске.
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
            ThemeService.Instance.Initialize(dataDirectory);
        }

        /// <summary>
        /// Глобальный обработчик исключений UI-потока. Предотвращает аварийное
        /// завершение программы и показывает понятное диагностическое сообщение.
        /// </summary>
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

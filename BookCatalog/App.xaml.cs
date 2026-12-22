using System.Windows;
using System.Windows.Threading;
using BookCatalog.Views;

namespace BookCatalog
{
    public partial class App : Application
    {
        private void Application_DispatcherUnhandledException(
            object sender,
            DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;

            try
            {
                Window? owner = Current?.MainWindow?.IsVisible == true
                    ? Current.MainWindow
                    : null;

                GlassMessageDialog.ShowWarning(
                    owner,
                    "Непредвиденная ошибка",
                    e.Exception.Message,
                    subtitle: e.Exception.GetType().Name);
            }
            catch
            {
                MessageBox.Show(
                    e.Exception.Message,
                    "Книжный каталог — Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}

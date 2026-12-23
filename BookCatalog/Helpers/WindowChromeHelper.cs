using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Настраивает нативные атрибуты обрамления окна Windows 11 (светлая тема,
    /// системное скругление углов и нейтральная тонкая рамка).
    /// На Windows 10 и более ранних версиях вызовы безопасно игнорируются.
    /// </summary>
    public static class WindowChromeHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;

        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute);

        /// <summary>
        /// Применяет светлое оформление системной рамки окна и скруглённые углы Windows 11.
        /// Если дескриптор HWND ещё не создан, откладывает вызов до <see cref="Window.SourceInitialized"/>.
        /// </summary>
        /// <param name="window">Целевое окно WPF.</param>
        public static void ApplyLightChrome(Window window)
        {
            if (window == null)
                return;

            if (PresentationSource.FromVisual(window) != null)
            {
                TryApply(window);
            }
            else
            {
                void OnInitialized(object? _, EventArgs __)
                {
                    window.SourceInitialized -= OnInitialized;
                    TryApply(window);
                }
                window.SourceInitialized += OnInitialized;
            }
        }

        private static void TryApply(Window window)
        {
            try
            {
                if (!OperatingSystem.IsWindows())
                    return;

                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                // Выключаем тёмный режим системной рамки для согласованности со светлой темой.
                int darkMode = 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                {
                    int cornerPreference = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));

                    // COLORREF 0x00BBGGRR — нейтральная светло-тёплая рамка #DCD9D2.
                    int borderColor = 0x00D2D9DC;
                    DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
                }
            }
            catch
            {
                // Нефатальный отказ на старых сборках Windows.
            }
        }
    }
}

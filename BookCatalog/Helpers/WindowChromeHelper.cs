using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Настраивает нативные атрибуты обрамления окна Windows 11 (светлый или тёмный
    /// системный режим, скругление углов и нейтральная тонкая рамка).
    /// На Windows 10 и более ранних версиях неподдерживаемые вызовы безопасно игнорируются.
    /// </summary>
    public static class WindowChromeHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;

        private const int DWMWCP_ROUND = 2;

        // COLORREF в формате 0x00BBGGRR: #DCD9D2 (светлая тема) и #2E2D29 (тёмная тема).
        private const int LightBorderColor = 0x00D2D9DC;
        private const int DarkBorderColor = 0x00292D2E;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute);

        /// <summary>
        /// Применяет светлое или тёмное оформление системной рамки окна Windows.
        /// Если дескриптор HWND ещё не создан, откладывает вызов до <see cref="Window.SourceInitialized"/>.
        /// </summary>
        /// <param name="window">Целевое окно WPF.</param>
        /// <param name="isDark">Признак тёмной темы.</param>
        public static void ApplyChrome(Window window, bool isDark)
        {
            if (window == null)
                return;

            if (PresentationSource.FromVisual(window) != null)
            {
                TryApply(window, isDark);
            }
            else
            {
                void OnInitialized(object? _, EventArgs __)
                {
                    window.SourceInitialized -= OnInitialized;
                    TryApply(window, isDark);
                }
                window.SourceInitialized += OnInitialized;
            }
        }

        private static void TryApply(Window window, bool isDark)
        {
            try
            {
                if (!OperatingSystem.IsWindows())
                    return;

                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                int darkMode = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                {
                    int cornerPreference = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));

                    int borderColor = isDark ? DarkBorderColor : LightBorderColor;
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

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BookCatalog.Helpers
{
    /// <summary>
    /// Режимы системной подложки окна (используются переключателем в заголовке).
    /// </summary>
    public enum GlassBackdropMode
    {
        /// <summary>Непрозрачный встроенный градиентный фон без размытия рабочего стола.</summary>
        None,
        /// <summary>Системный материал Mica (Windows 11 22H2+).</summary>
        Mica,
        /// <summary>Полупрозрачное размытие Acrylic (Windows 11 22H2+ или fallback Windows 10).</summary>
        Acrylic,
        /// <summary>Вариант Tabbed / Mica Alt (Windows 11 22H2+).</summary>
        MicaAlt
    }

    /// <summary>
    /// Обёртка над нативными API Desktop Window Manager (DWM) для оформления окна
    /// в операционных системах Windows 10 и Windows 11:
    /// <list type="bullet">
    ///   <item>Windows 11 22H2+ (build 22621+): <c>DWMWA_SYSTEMBACKDROP_TYPE</c> и <c>DwmExtendFrameIntoClientArea</c>;</item>
    ///   <item>Windows 11 21H2+ (build 22000+): скруглённые углы, цвет рамки, тёмный системный режим;</item>
    ///   <item>Windows 10: резервная поддержка через <c>SetWindowCompositionAttribute</c>.</item>
    /// </list>
    /// Все вызовы защищены проверками версии ОС и блоком <c>try/catch</c>, чтобы
    /// приложение стабильно работало в любых окружениях.
    /// </summary>
    public static class WindowBlurHelper
    {
        // Константы атрибутов DWM из заголовочного файла Windows SDK (dwmapi.h).
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        // Константа стандартного скругления углов окна в Windows 11.
        private const int DWMWCP_ROUND = 2;

        // Значения перечисления DWM_SYSTEMBACKDROP_TYPE.
        private const int DWMSBT_NONE = 1;
        private const int DWMSBT_MAINWINDOW = 2;      // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic
        private const int DWMSBT_TABBEDWINDOW = 4;    // Mica Alt

        /// <summary>Поля расширения клиентской области DWM (значение -1 означает «на всё окно»).</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        // Состояния политики акцента для недокументированного API Windows 10.
        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
        }

        private enum WindowCompositionAttribute
        {
            WCA_ACCENT_POLICY = 19
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public uint GradientColor; // Формат 0xAABBGGRR
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public WindowCompositionAttribute Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        // Импорт Win32-функций DWM и user32.
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmExtendFrameIntoClientArea(
            IntPtr hwnd,
            ref MARGINS pMarInset);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(
            IntPtr hwnd,
            ref WindowCompositionAttributeData data);

        /// <summary>
        /// Применяет системные атрибуты оформления окна. Если дескриптор HWND ещё не создан,
        /// откладывает вызов до события <see cref="Window.SourceInitialized"/>.
        /// </summary>
        /// <param name="window">Целевое окно WPF.</param>
        /// <param name="mode">Желаемый режим подложки.</param>
        public static void ApplyGlassChrome(Window window, GlassBackdropMode mode = GlassBackdropMode.Acrylic)
        {
            if (window == null)
                return;

            if (PresentationSource.FromVisual(window) != null)
            {
                ApplyNativeAttributes(window, mode);
            }
            else
            {
                void OnInitialized(object? _, EventArgs __)
                {
                    window.SourceInitialized -= OnInitialized;
                    ApplyNativeAttributes(window, mode);
                }
                window.SourceInitialized += OnInitialized;
            }
        }

        /// <summary>
        /// Динамически переключает режим подложки уже открытого окна.
        /// </summary>
        /// <param name="window">Окно приложения.</param>
        /// <param name="mode">Новый режим подложки.</param>
        /// <returns><c>true</c>, если системный вызов завершился успешно.</returns>
        public static bool SetBackdropMode(Window window, GlassBackdropMode mode)
        {
            if (window == null)
                return false;

            return ApplyNativeAttributes(window, mode);
        }

        /// <summary>
        /// Непосредственно вызывает нативные API DWM / Composition для текущего HWND.
        /// </summary>
        private static bool ApplyNativeAttributes(Window window, GlassBackdropMode mode)
        {
            try
            {
                if (!OperatingSystem.IsWindows())
                    return false;

                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return false;

                // Очищаем цвет цели композиции WPF, иначе поверх DWM-подложки рисуется непрозрачный фон.
                var source = HwndSource.FromHwnd(hwnd);
                if (source?.CompositionTarget != null && mode != GlassBackdropMode.None)
                {
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                }

                // Активируем тёмную тему системного обрамления окна.
                int darkMode = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                // Скруглённые углы и тонкая рамка окна доступны начиная с Windows 11 (build 22000).
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                {
                    int cornerPreference = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));

                    // Формат цвета COLORREF: 0x00BBGGRR.
                    int borderColor = 0x0052463A;
                    DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
                }

                // Официальный API системной подложки Windows 11 22H2+ (build 22621+).
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
                {
                    // Для отображения системного размытия необходимо расширить DWM-рамку на всю клиентскую область.
                    var margins = mode == GlassBackdropMode.None
                        ? new MARGINS { cxLeftWidth = 0, cxRightWidth = 0, cyTopHeight = 0, cyBottomHeight = 0 }
                        : new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
                    DwmExtendFrameIntoClientArea(hwnd, ref margins);

                    int backdropType = mode switch
                    {
                        GlassBackdropMode.Mica => DWMSBT_MAINWINDOW,
                        GlassBackdropMode.Acrylic => DWMSBT_TRANSIENTWINDOW,
                        GlassBackdropMode.MicaAlt => DWMSBT_TABBEDWINDOW,
                        _ => DWMSBT_NONE
                    };

                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
                    return hr == 0;
                }

                // Резервный механизм для Windows 10.
                return ApplyWindows10CompositionBlur(hwnd, mode);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Включает Acrylic / BlurBehind на Windows 10 с помощью <c>SetWindowCompositionAttribute</c>.
        /// Выделяет неуправляемую память для структуры <see cref="AccentPolicy"/> и обязательно
        /// освобождает её в блоке <c>finally</c>.
        /// </summary>
        private static bool ApplyWindows10CompositionBlur(IntPtr hwnd, GlassBackdropMode mode)
        {
            AccentPolicy accent = new AccentPolicy
            {
                AccentState = mode switch
                {
                    GlassBackdropMode.Acrylic => AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    GlassBackdropMode.Mica or GlassBackdropMode.MicaAlt => AccentState.ACCENT_ENABLE_BLURBEHIND,
                    _ => AccentState.ACCENT_DISABLED
                },
                AccentFlags = 2,
                GradientColor = 0xCC120A07 // Тёмный полупрозрачный оттенок (0xAABBGGRR).
            };

            int size = Marshal.SizeOf(accent);
            IntPtr accentPtr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, accentPtr, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                    Data = accentPtr,
                    SizeOfData = size
                };
                return SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(accentPtr);
            }
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BookCatalog.Helpers
{
    public enum GlassBackdropMode
    {
        None,
        Mica,
        Acrylic,
        MicaAlt
    }

    /// <summary>
    /// Native Windows 10/11 DWM glass backdrop helper.
    /// - Windows 11 22H2+ (build 22621+): DWMWA_SYSTEMBACKDROP_TYPE + DwmExtendFrameIntoClientArea
    /// - Windows 11 21H2 (build 22000+): DWMWCP_ROUND, DWMWA_BORDER_COLOR, DWMWA_USE_IMMERSIVE_DARK_MODE
    /// - Windows 10 (build 18362+): SetWindowCompositionAttribute Acrylic/Blur fallback
    /// </summary>
    public static class WindowBlurHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        private const int DWMWCP_ROUND = 2;

        private const int DWMSBT_NONE = 1;
        private const int DWMSBT_MAINWINDOW = 2;      // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic
        private const int DWMSBT_TABBEDWINDOW = 4;    // Mica Alt

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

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
            public uint GradientColor; // 0xAABBGGRR
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public WindowCompositionAttribute Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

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

        public static bool SetBackdropMode(Window window, GlassBackdropMode mode)
        {
            if (window == null)
                return false;

            return ApplyNativeAttributes(window, mode);
        }

        private static bool ApplyNativeAttributes(Window window, GlassBackdropMode mode)
        {
            try
            {
                if (!OperatingSystem.IsWindows())
                    return false;

                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                    return false;

                // Ensure WPF composition target does not paint an opaque background over DWM glass.
                var source = HwndSource.FromHwnd(hwnd);
                if (source?.CompositionTarget != null && mode != GlassBackdropMode.None)
                {
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                }

                // Enable dark immersive mode (Win10 2004+ / Win11)
                int darkMode = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                // Windows 11 rounded corners & subtle glass border (build 22000+)
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                {
                    int cornerPreference = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));

                    // COLORREF 0x00BBGGRR
                    int borderColor = 0x0052463A;
                    DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
                }

                // Windows 11 22H2+ native system backdrop (requires extended DWM glass frame!)
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
                {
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

                // Windows 10 Acrylic / Blur fallback via SetWindowCompositionAttribute
                return ApplyWindows10CompositionBlur(hwnd, mode);
            }
            catch
            {
                return false;
            }
        }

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
                GradientColor = 0xCC120A07 // 0xAABBGGRR dark translucent tint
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


using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MediaSuite.UI;

public static class WindowTheme
{
    private enum Attribute
    {
        ImmersiveDarkMode = 20,
        BorderColor = 34,
        CaptionColor = 35,
        TextColor = 36
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, Attribute attribute, ref int value, int size);

    public static void Apply(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            if (SystemParameters.HighContrast)
                return;

            var hwnd = new WindowInteropHelper(window).Handle;
            int dark = 1;
            DwmSetWindowAttribute(hwnd, Attribute.ImmersiveDarkMode, ref dark, sizeof(int));
            SetColor(Attribute.CaptionColor, Color.FromRgb(0x19, 0x1A, 0x1E));
            SetColor(Attribute.BorderColor, Color.FromRgb(0x32, 0x34, 0x3A));
            SetColor(Attribute.TextColor, Color.FromRgb(0xDE, 0xE3, 0xEB));

            void SetColor(Attribute attribute, Color color)
            {
                // DWM expects COLORREF and keeps native caption buttons and hit testing.
                int value = color.R | color.G << 8 | color.B << 16;
                DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));
            }
        };
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DotNetLab.DepSniff.Wpf.Services;

internal static class WindowThemeService
{
    private const int UseImmersiveDarkMode = 20;
    private const int UseImmersiveDarkModeLegacy = 19;
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    public static void ApplyCaption(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;

        if (DwmSetWindowAttribute(handle, UseImmersiveDarkMode, 1, sizeof(int)) is not 0)
        {
            _ = DwmSetWindowAttribute(handle, UseImmersiveDarkModeLegacy, 1, sizeof(int));
        }

        var background = ((SolidColorBrush)window.FindResource("SurfaceBrush")).Color;
        var foreground = ((SolidColorBrush)window.FindResource("PrimaryTextBrush")).Color;
        _ = DwmSetWindowAttribute(handle, CaptionColor, ToColorRef(background), sizeof(int));
        _ = DwmSetWindowAttribute(handle, TextColor, ToColorRef(foreground), sizeof(int));
    }

    private static int ToColorRef(Color color) => color.R | color.G << 8 | color.B << 16;

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int valueSize);
}

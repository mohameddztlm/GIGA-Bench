using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GigaBench.Services;

/// <summary>Dark title bar on Windows 10/11.</summary>
public static class WindowTheme
{
    public static void ApplyDark(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));        // dark mode
            int caption = 0x00181212;                                     // 18,18,24 as 0x00BBGGRR
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));   // caption color (Windows 11)
        }
        catch { }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

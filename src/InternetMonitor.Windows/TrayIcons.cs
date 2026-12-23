using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace InternetMonitor.Windows;

internal static class TrayIcons
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public static Icon Create(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var background = new SolidBrush(Color.FromArgb(35, 43, 54));
            using var foreground = new SolidBrush(color);
            graphics.FillEllipse(background, 1, 1, 30, 30);
            graphics.FillRectangle(foreground, 7, 19, 4, 6);
            graphics.FillRectangle(foreground, 14, 14, 4, 11);
            graphics.FillRectangle(foreground, 21, 8, 4, 17);
        }
        IntPtr handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally { DestroyIcon(handle); }
    }
}

using System;
using System.Drawing;
using System.IO;

namespace ScreenShotManager.Shared.Helpers;

/// <summary>
/// Helper class for loading application icons
/// </summary>
public static class IconHelper
{
    /// <summary>
    /// Creates the system tray icon
    /// </summary>
    public static Icon CreateTrayIcon()
    {
        try
        {
            // Try to load icon from file
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Icon", "app.ico");
            
            if (File.Exists(iconPath))
            {
                // Ask for the tray size so Windows picks the matching frame (16/20/24) instead of shrinking 32px
                return new Icon(iconPath, System.Windows.Forms.SystemInformation.SmallIconSize);
            }
            
            // Fallback: create simple icon programmatically
            return CreateFallbackIcon();
        }
        catch
        {
            return CreateFallbackIcon();
        }
    }
    
    /// <summary>
    /// Loads one of the app's icon PNGs (Assets/Icons) as a WinForms image for the tray menu.
    /// Returns null if the resource is missing so the menu still works without it.
    /// </summary>
    public static Image? LoadMenuImage(string name)
    {
        try
        {
            var info = System.Windows.Application.GetResourceStream(
                new Uri($"pack://application:,,,/Assets/Icons/{name}.png", UriKind.Absolute));
            if (info == null) return null;
            using var stream = info.Stream;
            using var source = new Bitmap(stream);
            return new Bitmap(source); // copy so the stream can close
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static Icon CreateFallbackIcon()
    {
        var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.FillRectangle(new SolidBrush(Color.FromArgb(30, 144, 255)), 4, 4, 24, 24);
            g.DrawRectangle(new Pen(Color.White, 2), 6, 6, 20, 20);
            g.FillEllipse(Brushes.White, 12, 12, 8, 8);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }
}


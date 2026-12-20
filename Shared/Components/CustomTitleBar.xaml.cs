using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace ScreenShotManager.Shared.Components;

public partial class CustomTitleBar
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(CustomTitleBar), 
            new PropertyMetadata("ScreenShotManager"));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public CustomTitleBar()
    {
        InitializeComponent();
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this)!.WindowState = WindowState.Minimized;
    }

    private void BtnMaximize_Click(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null) return;
        
        if (window.WindowState == WindowState.Maximized)
        {
            window.WindowState = WindowState.Normal;
            BtnMaximize.Content = "\uE922"; // Maximize glyph
        }
        else
        {
            window.WindowState = WindowState.Maximized;
            BtnMaximize.Content = "\uE923"; // Restore glyph
        }
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        Window.GetWindow(this)?.Close();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            BtnMaximize_Click(sender, e);
        }
        else
        {
            Window.GetWindow(this)?.DragMove();
        }
    }

    // Windows 11: rounded corners and a dark frame on our borderless windows. Earlier Windows ignores both.
    private void TitleBar_Loaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null) return;
        var hwnd = new WindowInteropHelper(window).Handle;
        int on = 1, round = 2; // DWMWCP_ROUND
        _ = DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));    // DWMWA_USE_IMMERSIVE_DARK_MODE
        _ = DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

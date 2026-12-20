using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace ScreenShotManager.Shared.Components;

public partial class CustomDropdown
{
    public static readonly DependencyProperty SelectedValueProperty =
        DependencyProperty.Register(
            nameof(SelectedValue), 
            typeof(string), 
            typeof(CustomDropdown), 
            new FrameworkPropertyMetadata(
                "PNG", 
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedValueChanged));

    public string SelectedValue
    {
        get => (string)GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public event EventHandler<string>? SelectionChanged;

    public CustomDropdown()
    {
        InitializeComponent();
        UpdateSelectedText();
        
        // Close popup when parent scrolls
        Loaded += (_, _) =>
        {
            var scrollViewer = FindParentScrollViewer(this);
            if (scrollViewer != null)
            {
                scrollViewer.ScrollChanged += (_, _) =>
                {
                    if (DropdownPopup.IsOpen)
                    {
                        DropdownPopup.IsOpen = false;
                    }
                };
            }
        };
    }

    private ScrollViewer? FindParentScrollViewer(DependencyObject child)
    {
        var parent = System.Windows.Media.VisualTreeHelper.GetParent(child);
        
        if (parent == null)
            return null;
            
        if (parent is ScrollViewer scrollViewer)
            return scrollViewer;
            
        return FindParentScrollViewer(parent);
    }

    private static void OnSelectedValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CustomDropdown dropdown)
        {
            dropdown.UpdateSelectedText();
            dropdown.SelectionChanged?.Invoke(dropdown, dropdown.SelectedValue);
        }
    }

    private void UpdateSelectedText()
    {
        SelectedText.Text = SelectedValue?.ToUpper() switch
        {
            "PNG" => "PNG (Recommended)",
            "JPEG" or "JPG" => "JPEG",
            "BMP" => "BMP",
            _ => "PNG (Recommended)",
        };
    }

    private void DropdownButton_Click(object sender, RoutedEventArgs e)
    {
        DropdownPopup.IsOpen = !DropdownPopup.IsOpen;
    }

    // Popup drops 4px from its trigger and fades in; the chevron turns to show the open state.
    private void DropdownPopup_Opened(object? sender, EventArgs e)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(150);
        PopupPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        if (SystemParameters.ClientAreaAnimation)
            PopupSlide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(-4, 0, duration) { EasingFunction = ease });
        ChevronRotate.Angle = 180;
    }

    private void DropdownPopup_Closed(object? sender, EventArgs e) => ChevronRotate.Angle = 0;

    private void Item_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string value)
        {
            SelectedValue = value;
            DropdownPopup.IsOpen = false;
        }
    }
}


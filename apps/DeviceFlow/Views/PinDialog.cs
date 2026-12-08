using System.Windows;
using System.Windows.Controls;

namespace DeviceFlow.Views;

/// <summary>A small dialog that asks for the PIN printed on, or in the manual of, a Bluetooth device.</summary>
public sealed class PinDialog : Window
{
    private readonly TextBox _pinBox;

    private PinDialog()
    {
        Title = "Enter PIN";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Style = (Style)FindResource("AppWindow");

        var panel = new StackPanel { Margin = new Thickness(20), Width = 340 };
        panel.Children.Add(new TextBlock
        {
            Text = "Type the PIN (a short number) for this device. It's often 0000 or 1234, or it's written in the device's instructions.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });

        _pinBox = new TextBox { Padding = new Thickness(6), FontSize = 18 };
        _pinBox.SetResourceReference(BackgroundProperty, "CardBrush");
        _pinBox.SetResourceReference(ForegroundProperty, "TextBrush");
        _pinBox.SetResourceReference(BorderBrushProperty, "ButtonBorderBrush");
        _pinBox.SetResourceReference(TextBox.CaretBrushProperty, "TextBrush");
        panel.Children.Add(_pinBox);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
        };
        var ok = new Button { Content = "Pair", IsDefault = true, MinWidth = 80, Style = (Style)FindResource("AccentButton") };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0), Style = (Style)FindResource("ActionButton") };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);

        Content = panel;
        Loaded += (_, _) => _pinBox.Focus();
    }

    /// <summary>Returns the PIN, or null if the user cancelled.</summary>
    public static string? Ask(Window owner)
    {
        var dialog = new PinDialog { Owner = owner };
        return dialog.ShowDialog() == true ? dialog._pinBox.Text.Trim() : null;
    }
}

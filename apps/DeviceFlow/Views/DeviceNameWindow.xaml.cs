using System.Windows;

namespace DeviceFlow.Views;

/// <summary>
/// After adding a device: a big green check, "Now connected", and an optional new name.
/// Also used on its own to rename a device (when its name is clicked).
/// </summary>
public partial class DeviceNameWindow : Window
{
    private DeviceNameWindow(string currentName, string originalName, bool justAdded)
    {
        InitializeComponent();
        NameBox.Text = currentName;
        DeviceNameText.Text = currentName;

        if (!justAdded)
        {
            Title = "Rename device";
            SuccessHeader.Visibility = Visibility.Collapsed;
            QuestionText.Text = $"What would you like to call {currentName}?";
            SkipButton.Content = "Cancel";
            LaterText.Visibility = Visibility.Collapsed;
        }

        OriginalNameText.Text = currentName != originalName
            ? $"Its original name is \"{originalName}\". Clear the box to use it again."
            : "";
        OriginalNameText.Visibility = OriginalNameText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    /// <summary>The name that was saved (an empty string means "use the original name"), or null for Skip/Cancel.</summary>
    public string? ChosenName { get; private set; }

    /// <summary>Shows the "Now connected" window. Returns the new name, or null if the user skipped.</summary>
    public static string? ShowAdded(Window? owner, string name) => Show(owner, name, name, justAdded: true);

    /// <summary>Shows the rename window. Returns the new name ("" to go back to the original), or null if cancelled.</summary>
    public static string? ShowRename(Window? owner, string currentName, string originalName) =>
        Show(owner, currentName, originalName, justAdded: false);

    private static string? Show(Window? owner, string currentName, string originalName, bool justAdded)
    {
        var window = new DeviceNameWindow(currentName, originalName, justAdded);
        if (owner is { IsVisible: true }) window.Owner = owner;
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window.ShowDialog() == true ? window.ChosenName : null;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ChosenName = NameBox.Text.Trim();
        DialogResult = true;
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}

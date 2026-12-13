using Avalonia.Controls;
using Avalonia.Interactivity;

namespace EventStore.Avalonia;

/// <summary>
/// Interaction logic for ConfirmWindow.axaml.
/// </summary>
public partial class ConfirmWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmWindow"/> class.
    /// </summary>
    public ConfirmWindow()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmWindow"/> class with a custom message.
    /// </summary>
    /// <param name="message">The confirmation message.</param>
    public ConfirmWindow(string message)
    {
        this.InitializeComponent();
        this.MessageText.Text = message;
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        this.Close(true);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        this.Close(false);
    }
}
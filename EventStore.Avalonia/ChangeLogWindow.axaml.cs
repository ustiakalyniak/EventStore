using Avalonia.Controls;
using EventStore.Avalonia.ViewModels;

namespace EventStore.Avalonia;

/// <summary>
/// Represents the change log and revision requests window (UC 23).
/// </summary>
public partial class ChangeLogWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeLogWindow"/> class.
    /// </summary>
    public ChangeLogWindow()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeLogWindow"/> class with a view model.
    /// </summary>
    /// <param name="viewModel">The change log view model.</param>
    public ChangeLogWindow(ChangeLogViewModel viewModel)
        : this()
    {
        this.DataContext = viewModel;
    }
}
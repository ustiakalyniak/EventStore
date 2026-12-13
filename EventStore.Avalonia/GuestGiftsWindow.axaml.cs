using Avalonia.Controls;
using EventStore.Avalonia.ViewModels;

namespace EventStore.Avalonia;

/// <summary>
/// Represents the guest gifts planning and tracking window (UC 24).
/// </summary>
public partial class GuestGiftsWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuestGiftsWindow"/> class.
    /// </summary>
    public GuestGiftsWindow()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GuestGiftsWindow"/> class with a view model.
    /// </summary>
    /// <param name="viewModel">The guest gifts view model.</param>
    public GuestGiftsWindow(GuestGiftsViewModel viewModel)
        : this()
    {
        this.DataContext = viewModel;
    }
}
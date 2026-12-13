using Avalonia.Controls;
using EventStore.Avalonia.ViewModels;

namespace EventStore.Avalonia;

/// <summary>
/// Represents the event timeline and run-of-show window.
/// </summary>
public partial class EventTimelineWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EventTimelineWindow"/> class.
    /// </summary>
    public EventTimelineWindow()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EventTimelineWindow"/> class with a view model.
    /// </summary>
    /// <param name="viewModel">The timeline view model.</param>
    public EventTimelineWindow(EventTimelineViewModel viewModel)
        : this()
    {
        this.DataContext = viewModel;
    }
}
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using EventStore.Avalonia.ViewModels;

namespace EventStore.Avalonia;

/// <summary>
/// Represents the main application window.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        this.InitializeComponent();
    }

    /// <inheritdoc />
    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (this.DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.LoadEventsAsync();
        }
    }

    /// <summary>
    /// Відкриває генератор таймінгу та розкладу дня для обраної події (UC 22).
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="RoutedEventArgs"/> instance containing the event data.</param>
    private async void OnOpenTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (this.DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        // Підстав назву властивості обраної події з твого MainWindowViewModel (наприклад, viewModel.SelectedEvent)
        var selectedEvent = viewModel.SelectedEvent;
        if (selectedEvent == null)
        {
            return;
        }

        var vm = new EventTimelineViewModel(selectedEvent.Id, selectedEvent.Name);
        var window = new EventTimelineWindow(vm);
        await window.ShowDialog(this);
    }

    /// <summary>
    /// Викликає підтвердження видалення та видаляє обрану подію за потреби.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="RoutedEventArgs"/> instance containing the event data.</param>
    private async void OnDeleteEventClick(object? sender, RoutedEventArgs e)
    {
        var confirmWindow = new ConfirmWindow("Ви дійсно хочете видалити цю подію разом з усіма даними?");
        var result = await confirmWindow.ShowDialog<bool>(this);

        if (result && this.DataContext is MainWindowViewModel viewModel)
        {
            if (viewModel.DeleteEventCommand.CanExecute(null))
            {
                viewModel.DeleteEventCommand.Execute(null);
            }
        }
    }
}
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using EventStore.Avalonia.ViewModels;

namespace EventStore.Avalonia;

/// <summary>
/// Represents the window for managing the event's guest list.
/// </summary>
public partial class GuestListWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuestListWindow"/> class.
    /// </summary>
    public GuestListWindow()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Invoked when the window is opened. Initializes the view model.
    /// </summary>
    /// <param name="e">The event arguments.</param>
    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (this.DataContext is GuestListViewModel viewModel)
        {
            viewModel.RequestClose += (sender, args) => this.Close();
            await viewModel.InitializeAsync();
        }
    }

    /// <summary>
    /// Викликає підтвердження видалення та видаляє гостя за потреби.
    /// </summary>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">The <see cref="RoutedEventArgs"/> instance containing the event data.</param>
    private async void OnDeleteGuestClick(object? sender, RoutedEventArgs e)
    {
        var confirmWindow = new ConfirmWindow("Ви дійсно хочете видалити цього гостя зі списку?");
        var result = await confirmWindow.ShowDialog<bool>(this);

        if (result && sender is Button button && button.DataContext != null && this.DataContext is GuestListViewModel viewModel)
        {
            var guestVm = button.DataContext;

            try
            {
                // Шукаємо та викликаємо команду видалення у самого гостя (GuestItemViewModel)
                var deleteCommandProp = guestVm.GetType().GetProperty("DeleteCommand") ?? guestVm.GetType().GetProperty("Delete");
                if (deleteCommandProp != null)
                {
                    if (deleteCommandProp.GetValue(guestVm) is System.Windows.Input.ICommand cmd)
                    {
                        if (cmd.CanExecute(null))
                        {
                            cmd.Execute(null);
                        }
                        else if (cmd.CanExecute(guestVm))
                        {
                            cmd.Execute(guestVm);
                        }
                    }
                }
                else
                {
                    // Якщо команди немає, видаляємо з колекції та оновлюємо ініціалізацію
                    viewModel.Guests.Remove((dynamic)guestVm);
                }
            }
            catch (Exception ex)
            {
                viewModel.StatusMessage = $"Помилка видалення: {ex.Message}";
            }

            // Оновлюємо стан в'ю-моделі (перезавантаження з бази та оновлення лічильників)
            await viewModel.InitializeAsync();
        }
    }
}
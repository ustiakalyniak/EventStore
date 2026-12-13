using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using EventStore.BLL.Services;
using EventStore.DAL.Models;

namespace EventStore.Avalonia;

/// <summary>
/// Вікно для візуального керування розсадкою гостей за столами.
/// </summary>
public partial class SeatingWindow : Window
{
    private readonly EventService eventService = null!;
    private readonly int eventId;
    private readonly Dictionary<int, string> draftNotes = new ();
    private List<Guest> allGuests = new ();
    private List<SeatingTable> tablesList = new ();

    /// <summary>
    /// Initializes a new instance of the <see cref="SeatingWindow"/> class.
    /// </summary>
    public SeatingWindow()
    {
        this.InitializeComponent();
        this.lstTables.AddHandler(Button.ClickEvent, this.OnTablesListButtonClick);
        this.lstGuests.AddHandler(Button.ClickEvent, this.OnGuestsListButtonClick);
        this.lstGuests.AddHandler(TextBox.TextChangedEvent, this.OnGuestNoteTextChanged);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SeatingWindow"/> class with services.
    /// </summary>
    /// <param name="eventService">Сервіс управління подіями.</param>
    /// <param name="eventId">Ідентифікатор поточної події.</param>
    public SeatingWindow(EventService eventService, int eventId)
        : this()
    {
        this.eventService = eventService;
        this.eventId = eventId;
        this.Loaded += async (s, e) => await this.ReloadAllAsync();
    }

    private async Task ReloadAllAsync()
    {
        var previousNotesByGuestId = this.allGuests.ToDictionary(g => g.Id, g => g.Notes);

        try
        {
            var tablesResult = await this.eventService.GetTablesByEventIdAsync(this.eventId);
            var guestsResult = await this.eventService.GetGuestsByEventIdAsync(this.eventId);

            if (tablesResult.IsSuccess && tablesResult.Data != null)
            {
                this.tablesList = tablesResult.Data;
            }

            if (guestsResult.IsSuccess && guestsResult.Data != null && guestsResult.Data.Count > 0)
            {
                foreach (var loadedGuest in guestsResult.Data)
                {
                    if (previousNotesByGuestId.TryGetValue(loadedGuest.Id, out var savedNote)
                        && !string.IsNullOrWhiteSpace(savedNote)
                        && (string.IsNullOrWhiteSpace(loadedGuest.Notes)
                            || savedNote.Length > loadedGuest.Notes.Length))
                    {
                        loadedGuest.Notes = savedNote;
                    }
                }

                this.allGuests = guestsResult.Data;
            }
        }
        catch (Exception ex)
        {
            this.ShowError($"Помилка оновлення даних: {ex.Message}");
        }

        this.RefreshUI();
    }

    private void RefreshUI()
    {
        int seatedCount = this.allGuests.Count(g => g.TableId.HasValue && this.tablesList.Any(t => t.Id == g.TableId.Value));
        int unseatedCount = this.allGuests.Count - seatedCount;
        this.txtStatsSeated.Text = $"✅ Розсаджено: {seatedCount}";
        this.txtStatsUnseated.Text = $"⏳ Без столу: {unseatedCount}";

        var tableViewModels = this.tablesList.Select(table =>
        {
            var seated = this.allGuests
                .Where(g => g.TableId == table.Id)
                .Select(g => new SeatedGuestBadge
                {
                    GuestId = g.Id,
                    Name = g.Name,
                    Notes = g.Notes ?? string.Empty,
                })
                .ToList();

            return new TableCardViewModel(table, seated);
        }).ToList();

        this.lstTables.ItemsSource = null;
        this.lstTables.ItemsSource = tableViewModels;

        var guestViewModels = this.allGuests.Select(guest =>
        {
            var assignedTable = this.tablesList.FirstOrDefault(t => t.Id == guest.TableId);
            string displayNotes = this.draftNotes.TryGetValue(guest.Id, out var draft)
                ? draft
                : (guest.Notes ?? string.Empty);

            return new GuestCardViewModel(guest, this.tablesList, assignedTable, displayNotes);
        }).ToList();

        this.lstGuests.ItemsSource = null;
        this.lstGuests.ItemsSource = guestViewModels;
    }

    private void ShowError(string message)
    {
        this.txtTableError.Text = $"⚠️ {message}";
        this.ErrorBanner.IsVisible = true;
    }

    private void HideError()
    {
        this.ErrorBanner.IsVisible = false;
    }

    private void OnGuestNoteTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is TextBox { DataContext: GuestCardViewModel guestVm } textBox)
        {
            string currentText = textBox.Text ?? string.Empty;
            this.draftNotes[guestVm.GuestId] = currentText;
            guestVm.Notes = currentText;
        }
    }

    private TextBox? GetCardNoteTextBox(Button button)
    {
        if (button.Parent is Grid grid)
        {
            var boxInGrid = grid.Children.OfType<TextBox>().FirstOrDefault();
            if (boxInGrid != null)
            {
                return boxInGrid;
            }
        }

        var cardPanel = button.FindAncestorOfType<StackPanel>();
        return cardPanel?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
    }

    private async Task PersistGuestNoteAsync(int guestId, string noteToSave, GuestCardViewModel guestVm)
    {
        string normalized = noteToSave.Trim();
        this.draftNotes.Remove(guestId);
        guestVm.Notes = normalized;

        var guest = this.allGuests.FirstOrDefault(g => g.Id == guestId);
        if (guest != null)
        {
            guest.Notes = normalized;
        }

        var saveResult = await this.eventService.UpdateGuestSeatingNotesAsync(this.eventId, guestId, normalized);
        if (!saveResult.IsSuccess)
        {
            this.ShowError(saveResult.ErrorMessage ?? "Не вдалося зберегти примітку розсадки.");
        }

        this.RefreshUI();
    }

    private async void OnAddTableClick(object? sender, RoutedEventArgs e)
    {
        this.HideError();

        string name = this.txtTableName.Text ?? string.Empty;
        if (!int.TryParse(this.txtTableCapacity.Text, out int capacity) || capacity <= 0)
        {
            capacity = 6;
        }

        var result = await this.eventService.AddTableAsync(this.eventId, name, capacity);
        if (result.IsSuccess)
        {
            this.txtTableName.Text = string.Empty;
            this.txtTableCapacity.Text = string.Empty;
            await this.ReloadAllAsync();
        }
        else
        {
            this.ShowError(result.ErrorMessage ?? "Не вдалося створити стіл.");
        }
    }

    private async void OnTablesListButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button)
        {
            return;
        }

        if (button.Name == "btnDeleteTable" && button.DataContext is TableCardViewModel tableVm)
        {
            var confirmWindow = new ConfirmWindow($"Ви дійсно хочете видалити стіл '{tableVm.Name}'?");
            var confirmed = await confirmWindow.ShowDialog<bool>(this);

            if (confirmed)
            {
                this.HideError();
                await this.eventService.DeleteTableAsync(tableVm.Id);
                await this.ReloadAllAsync();
            }
        }
        else if (button.Name == "btnRemoveGuest" && button.DataContext is SeatedGuestBadge badge)
        {
            this.HideError();
            var result = await this.eventService.AssignGuestWithCapacityCheckAsync(this.eventId, badge.GuestId, null);
            if (result.IsSuccess)
            {
                var guest = this.allGuests.FirstOrDefault(g => g.Id == badge.GuestId);
                if (guest != null)
                {
                    guest.TableId = null;
                }

                await this.ReloadAllAsync();
            }
            else
            {
                this.ShowError(result.ErrorMessage ?? "Не вдалося зняти гостя зі столу.");
            }
        }
    }

    private async void OnGuestsListButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button || button.DataContext is not GuestCardViewModel guestVm)
        {
            return;
        }

        this.HideError();
        var noteBox = this.GetCardNoteTextBox(button);

        if (button.Name == "btnAssignGuest")
        {
            if (guestVm.SelectedTable == null)
            {
                this.ShowError($"Оберіть стіл зі списку для гостя «{guestVm.Name}».");
                return;
            }

            var currentGuest = this.allGuests.FirstOrDefault(g => g.Id == guestVm.GuestId);
            string latestNote = (noteBox?.Text
                ?? (this.draftNotes.TryGetValue(guestVm.GuestId, out var draft) ? draft : guestVm.Notes)
                ?? currentGuest?.Notes
                ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(latestNote))
            {
                if (currentGuest != null)
                {
                    currentGuest.Notes = latestNote;
                }

                await this.eventService.UpdateGuestSeatingNotesAsync(this.eventId, guestVm.GuestId, latestNote);
            }

            var assignResult = await this.eventService.AssignGuestWithCapacityCheckAsync(
                this.eventId,
                guestVm.GuestId,
                guestVm.SelectedTable.Id);

            if (assignResult.IsSuccess)
            {
                if (currentGuest != null)
                {
                    currentGuest.TableId = guestVm.SelectedTable.Id;
                }

                this.draftNotes.Remove(guestVm.GuestId);
                await this.ReloadAllAsync();
            }
            else
            {
                this.ShowError(assignResult.ErrorMessage ?? "Не вдалося посадити гостя за стіл.");
            }
        }
        else if (button.Tag is string tagText)
        {
            string current = (noteBox?.Text
                ?? (this.draftNotes.TryGetValue(guestVm.GuestId, out var draft) ? draft : guestVm.Notes))?.Trim()
                ?? string.Empty;

            string updatedNote = string.IsNullOrWhiteSpace(current)
                ? tagText
                : (current.Contains(tagText, StringComparison.OrdinalIgnoreCase) ? current : $"{current}; {tagText}");

            await this.PersistGuestNoteAsync(guestVm.GuestId, updatedNote, guestVm);
        }
        else if (button.Name == "btnSaveNote")
        {
            string currentText = noteBox?.Text
                ?? (this.draftNotes.TryGetValue(guestVm.GuestId, out var draft) ? draft : guestVm.Notes)
                ?? string.Empty;

            await this.PersistGuestNoteAsync(guestVm.GuestId, currentText, guestVm);
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        this.Close();
    }

    private sealed class SeatedGuestBadge
    {
        public int GuestId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Notes { get; set; } = string.Empty;

        public bool HasNotes => !string.IsNullOrWhiteSpace(this.Notes);
    }

    private sealed class TableCardViewModel
    {
        public TableCardViewModel(SeatingTable table, List<SeatedGuestBadge> seatedGuests)
        {
            this.Id = table.Id;
            this.Name = table.Name;
            this.Capacity = table.Capacity;
            this.SeatedGuests = seatedGuests;

            int count = seatedGuests.Count;
            this.OccupancyText = $"Зайнято: {count} / {table.Capacity} місць";

            if (count > table.Capacity)
            {
                this.StatusBadgeText = "Переповнено!";
                this.StatusBadgeBackground = SolidColorBrush.Parse("#FFEBEE");
                this.StatusBadgeForeground = SolidColorBrush.Parse("#C62828");
            }
            else if (count == table.Capacity)
            {
                this.StatusBadgeText = "Заповнено";
                this.StatusBadgeBackground = SolidColorBrush.Parse("#FFF3E0");
                this.StatusBadgeForeground = SolidColorBrush.Parse("#E65100");
            }
            else
            {
                this.StatusBadgeText = $"Вільно: {table.Capacity - count}";
                this.StatusBadgeBackground = SolidColorBrush.Parse("#E8F5E9");
                this.StatusBadgeForeground = SolidColorBrush.Parse("#2E7D32");
            }
        }

        public int Id { get; }

        public string Name { get; }

        public int Capacity { get; }

        public List<SeatedGuestBadge> SeatedGuests { get; }

        public string OccupancyText { get; }

        public string StatusBadgeText { get; }

        public IBrush StatusBadgeBackground { get; }

        public IBrush StatusBadgeForeground { get; }
    }

    private sealed class GuestCardViewModel : INotifyPropertyChanged
    {
        private SeatingTable? selectedTable;
        private string notes;

        public GuestCardViewModel(Guest guest, List<SeatingTable> availableTables, SeatingTable? assignedTable, string initialNotes)
        {
            this.GuestId = guest.Id;
            this.Name = guest.Name;
            this.AvailableTables = availableTables;
            this.selectedTable = assignedTable;
            this.notes = initialNotes;

            if (assignedTable != null)
            {
                this.AssignedTableLabel = $"🪑 Стіл: {assignedTable.Name}";
                this.TableBadgeBackground = SolidColorBrush.Parse("#E8F5E9");
                this.TableBadgeForeground = SolidColorBrush.Parse("#2E7D32");
            }
            else
            {
                this.AssignedTableLabel = "⏳ Не розсаджений";
                this.TableBadgeBackground = SolidColorBrush.Parse("#FFF3E0");
                this.TableBadgeForeground = SolidColorBrush.Parse("#E65100");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public int GuestId { get; }

        public string Name { get; }

        public List<SeatingTable> AvailableTables { get; }

        public string AssignedTableLabel { get; }

        public IBrush TableBadgeBackground { get; }

        public IBrush TableBadgeForeground { get; }

        public bool HasNotes => !string.IsNullOrWhiteSpace(this.notes);

        public string NotesDisplay => $"📌 Умови/примітка: {this.notes}";

        public SeatingTable? SelectedTable
        {
            get => this.selectedTable;
            set
            {
                if (this.selectedTable != value)
                {
                    this.selectedTable = value;
                    this.OnPropertyChanged();
                }
            }
        }

        public string Notes
        {
            get => this.notes;
            set
            {
                if (this.notes != value)
                {
                    this.notes = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.HasNotes));
                    this.OnPropertyChanged(nameof(this.NotesDisplay));
                }
            }
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
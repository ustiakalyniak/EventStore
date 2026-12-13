using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EventStore.DAL.Repositories;

namespace EventStore.Avalonia.ViewModels;

/// <summary>
/// ViewModel for managing an event wish list and assigning items to existing guests (UC 24).
/// </summary>
public partial class GuestGiftsViewModel : ObservableObject
{
    /// <summary>
    /// Represents the unassigned option in the guest selector.
    /// </summary>
    public const string UnassignedGuestOption = "Не призначено (вільно)";

    private static readonly Dictionary<int, List<GiftItem>> WishListCache = new Dictionary<int, List<GiftItem>>();
    private readonly List<GiftItem> allItems = new List<GiftItem>();
    private readonly IEventRepository? repository;

    [ObservableProperty]
    private string giftTitle = string.Empty;

    [ObservableProperty]
    private string estimatedCostText = "0";

    [ObservableProperty]
    private string selectedGuestOption = UnassignedGuestOption;

    [ObservableProperty]
    private string selectedFilter = "Усі";

    [ObservableProperty]
    private string? validationMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="GuestGiftsViewModel"/> class.
    /// </summary>
    /// <param name="eventId">The event identifier.</param>
    /// <param name="eventName">The event name.</param>
    /// <param name="repository">Optional repository for loading invited guests of the event.</param>
    public GuestGiftsViewModel(int eventId, string eventName, IEventRepository? repository = null)
    {
        this.EventId = eventId;
        this.EventTitle = string.IsNullOrWhiteSpace(eventName) ? $"Подія #{eventId}" : eventName;
        this.repository = repository;

        this.AvailableGuests.Add(UnassignedGuestOption);
        this.LoadSavedItems();
        this.RefreshVisibleItems();
    }

    /// <summary>
    /// Gets the event identifier.
    /// </summary>
    public int EventId { get; }

    /// <summary>
    /// Gets the display title of the event.
    /// </summary>
    public string EventTitle { get; }

    /// <summary>
    /// Gets the list of available guest options loaded from the event's guest list.
    /// </summary>
    public ObservableCollection<string> AvailableGuests { get; } = new ObservableCollection<string>();

    /// <summary>
    /// Gets available status filter options.
    /// </summary>
    public IReadOnlyList<string> FilterOptions { get; } = new[]
    {
        "Усі",
        "Вільне",
        "Заброньовано",
        "Подаровано",
    };

    /// <summary>
    /// Gets the currently visible wish list items matching the active filter.
    /// </summary>
    public ObservableCollection<GiftItem> VisibleGifts { get; } = new ObservableCollection<GiftItem>();

    /// <summary>
    /// Gets a value indicating whether there are no visible wish list items.
    /// </summary>
    public bool IsEmpty => this.VisibleGifts.Count == 0;

    /// <summary>
    /// Gets a value indicating whether no real guests are invited to the event yet.
    /// </summary>
    public bool HasNoInvitedGuests => this.AvailableGuests.Count <= 1;

    /// <summary>
    /// Gets the summary statistics text for the event's wish list.
    /// </summary>
    public string SummaryStatsText
    {
        get
        {
            int totalCount = this.allItems.Count;
            int reservedCount = this.allItems.Count(g => g.Status == "Заброньовано");
            int giftedCount = this.allItems.Count(g => g.Status == "Подаровано");
            decimal totalSum = this.allItems.Sum(g => g.EstimatedCost);
            string formattedSum = totalSum.ToString("0.##", CultureInfo.InvariantCulture);
            return $"У вішлісті: {totalCount}  |  Заброньовано: {reservedCount}  |  Подаровано: {giftedCount}  |  Сума: {formattedSum} грн";
        }
    }

    /// <summary>
    /// Loads existing guests of the event from the repository into the selector.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task LoadEventGuestsAsync()
    {
        this.AvailableGuests.Clear();
        this.AvailableGuests.Add(UnassignedGuestOption);

        if (this.repository != null)
        {
            var guests = await this.repository.GetGuestsByEventIdAsync(this.EventId);
            foreach (var guest in guests.Where(g => !string.IsNullOrWhiteSpace(g.Name)))
            {
                if (!this.AvailableGuests.Contains(guest.Name))
                {
                    this.AvailableGuests.Add(guest.Name);
                }
            }
        }

        if (!this.AvailableGuests.Contains(this.SelectedGuestOption))
        {
            this.SelectedGuestOption = UnassignedGuestOption;
        }

        this.OnPropertyChanged(nameof(this.HasNoInvitedGuests));
    }

    private static string GetStorageFilePath(int eventId)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "Gifts");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"event_{eventId}_gifts.json");
    }

    partial void OnSelectedFilterChanged(string value)
    {
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void AddGift()
    {
        if (string.IsNullOrWhiteSpace(this.GiftTitle))
        {
            this.ValidationMessage = "Введіть назву бажаного подарунка у вішліст.";
            return;
        }

        string normalizedCost = (this.EstimatedCostText ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(normalizedCost, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal cost) || cost < 0m)
        {
            this.ValidationMessage = "Вкажіть коректну орієнтовну вартість (0 або більше).";
            return;
        }

        this.ValidationMessage = null;

        bool isGuestSelected = !string.IsNullOrWhiteSpace(this.SelectedGuestOption)
            && this.SelectedGuestOption != UnassignedGuestOption;

        var item = new GiftItem
        {
            Id = Guid.NewGuid(),
            GiftTitle = this.GiftTitle.Trim(),
            EstimatedCost = cost,
            AssignedGuestName = isGuestSelected ? this.SelectedGuestOption : string.Empty,
            Status = isGuestSelected ? "Заброньовано" : "Вільне",
        };

        this.allItems.Add(item);
        this.GiftTitle = string.Empty;
        this.EstimatedCostText = "0";
        this.SelectedGuestOption = UnassignedGuestOption;

        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void AssignSelectedGuest(GiftItem? item)
    {
        if (item == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(this.SelectedGuestOption) || this.SelectedGuestOption == UnassignedGuestOption)
        {
            this.ValidationMessage = "Оберіть гостя зі списку запрошених, щоб закріпити за ним цей пункт.";
            return;
        }

        this.ValidationMessage = null;
        item.AssignedGuestName = this.SelectedGuestOption;
        if (item.Status == "Вільне")
        {
            item.Status = "Заброньовано";
        }

        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void ReleaseGuest(GiftItem? item)
    {
        if (item == null)
        {
            return;
        }

        item.AssignedGuestName = string.Empty;
        if (item.Status != "Подаровано")
        {
            item.Status = "Вільне";
        }

        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void MarkGifted(GiftItem? item)
    {
        if (item == null)
        {
            return;
        }

        item.Status = "Подаровано";
        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void RemoveGift(GiftItem? item)
    {
        if (item == null)
        {
            return;
        }

        if (this.allItems.Remove(item))
        {
            this.PersistItems();
            this.RefreshVisibleItems();
        }
    }

    private void RefreshVisibleItems()
    {
        IEnumerable<GiftItem> query = this.allItems;

        if (!string.IsNullOrWhiteSpace(this.SelectedFilter) && this.SelectedFilter != "Усі")
        {
            query = query.Where(g => g.Status == this.SelectedFilter);
        }

        this.VisibleGifts.Clear();
        foreach (var item in query)
        {
            this.VisibleGifts.Add(item);
        }

        this.OnPropertyChanged(nameof(this.IsEmpty));
        this.OnPropertyChanged(nameof(this.SummaryStatsText));
    }

    private void LoadSavedItems()
    {
        this.allItems.Clear();

        if (WishListCache.TryGetValue(this.EventId, out var cached) && cached.Count > 0)
        {
            this.allItems.AddRange(cached);
            return;
        }

        string filePath = GetStorageFilePath(this.EventId);
        if (!File.Exists(filePath))
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(filePath);
            var loaded = JsonSerializer.Deserialize<List<GiftItem>>(json);
            if (loaded != null && loaded.Count > 0)
            {
                WishListCache[this.EventId] = loaded;
                this.allItems.AddRange(loaded);
            }
        }
        catch
        {
            // Ігноруємо пошкоджений файл локального кешу.
        }
    }

    private void PersistItems()
    {
        var snapshot = this.allItems.ToList();
        WishListCache[this.EventId] = snapshot;

        try
        {
            string filePath = GetStorageFilePath(this.EventId);
            string json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }
        catch
        {
            // Ігноруємо помилку запису на диск, кеш у пам'яті збережеться.
        }
    }
}
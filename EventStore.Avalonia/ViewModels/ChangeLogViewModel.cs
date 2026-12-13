using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EventStore.Avalonia.Models;

namespace EventStore.Avalonia.ViewModels;

/// <summary>
/// ViewModel for managing event change requests and revision history (UC 23).
/// </summary>
public partial class ChangeLogViewModel : ObservableObject
{
    private static readonly Dictionary<int, List<ChangeLogItem>> ChangeCache = new Dictionary<int, List<ChangeLogItem>>();
    private readonly List<ChangeLogItem> allItems = new List<ChangeLogItem>();

    [ObservableProperty]
    private string selectedCategory = "Бюджет";

    [ObservableProperty]
    private string summary = string.Empty;

    [ObservableProperty]
    private string requestedBy = string.Empty;

    [ObservableProperty]
    private string selectedFilter = "Усі";

    [ObservableProperty]
    private string? validationMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeLogViewModel"/> class.
    /// </summary>
    /// <param name="eventId">The event identifier.</param>
    /// <param name="eventName">The event name.</param>
    public ChangeLogViewModel(int eventId, string eventName)
    {
        this.EventId = eventId;
        this.EventTitle = string.IsNullOrWhiteSpace(eventName) ? $"Подія #{eventId}" : eventName;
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
    /// Gets available categories for a change request.
    /// </summary>
    public IReadOnlyList<string> Categories { get; } = new[]
    {
        "Бюджет",
        "Гості",
        "Таймінг",
        "Локація",
        "Підрядники",
        "Інше",
    };

    /// <summary>
    /// Gets available filter options for the change log list.
    /// </summary>
    public IReadOnlyList<string> FilterOptions { get; } = new[]
    {
        "Усі",
        "Очікує",
        "Погоджено",
        "Відхилено",
    };

    /// <summary>
    /// Gets the currently visible filtered collection of change log items.
    /// </summary>
    public ObservableCollection<ChangeLogItem> VisibleItems { get; } = new ObservableCollection<ChangeLogItem>();

    /// <summary>
    /// Gets a value indicating whether there are no visible change entries.
    /// </summary>
    public bool IsEmpty => this.VisibleItems.Count == 0;

    /// <summary>
    /// Gets the summary text with total and approved counts.
    /// </summary>
    public string SummaryStatsText
    {
        get
        {
            int total = this.allItems.Count;
            int approved = this.allItems.Count(i => i.Status == "Погоджено");
            int pending = this.allItems.Count(i => i.Status == "Очікує");
            return $"Усього змін: {total}  |  Погоджено: {approved}  |  Очікують: {pending}";
        }
    }

    private static string GetStorageFilePath(int eventId)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "ChangeLogs");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"event_{eventId}_changelog.json");
    }

    partial void OnSelectedFilterChanged(string value)
    {
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void AddChangeRequest()
    {
        if (string.IsNullOrWhiteSpace(this.Summary))
        {
            this.ValidationMessage = "Опишіть, яка саме зміна потрібна та чому.";
            return;
        }

        this.ValidationMessage = null;

        var item = new ChangeLogItem
        {
            Id = Guid.NewGuid(),
            Category = string.IsNullOrWhiteSpace(this.SelectedCategory) ? "Інше" : this.SelectedCategory,
            Summary = this.Summary.Trim(),
            RequestedBy = string.IsNullOrWhiteSpace(this.RequestedBy) ? "Організатор" : this.RequestedBy.Trim(),
            Status = "Очікує",
            CreatedAt = DateTime.Now,
        };

        this.allItems.Insert(0, item);
        this.Summary = string.Empty;
        this.RequestedBy = string.Empty;

        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void ApproveItem(ChangeLogItem? item)
    {
        if (item == null)
        {
            return;
        }

        item.Status = "Погоджено";
        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void RejectItem(ChangeLogItem? item)
    {
        if (item == null)
        {
            return;
        }

        item.Status = "Відхилено";
        this.PersistItems();
        this.RefreshVisibleItems();
    }

    [RelayCommand]
    private void RemoveItem(ChangeLogItem? item)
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
        IEnumerable<ChangeLogItem> query = this.allItems;

        if (!string.IsNullOrWhiteSpace(this.SelectedFilter) && this.SelectedFilter != "Усі")
        {
            query = query.Where(i => i.Status == this.SelectedFilter);
        }

        this.VisibleItems.Clear();
        foreach (var entry in query)
        {
            this.VisibleItems.Add(entry);
        }

        this.OnPropertyChanged(nameof(this.IsEmpty));
        this.OnPropertyChanged(nameof(this.SummaryStatsText));
    }

    private void LoadSavedItems()
    {
        this.allItems.Clear();

        if (ChangeCache.TryGetValue(this.EventId, out var cached) && cached.Count > 0)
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
            var loaded = JsonSerializer.Deserialize<List<ChangeLogItem>>(json);
            if (loaded != null && loaded.Count > 0)
            {
                ChangeCache[this.EventId] = loaded;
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
        ChangeCache[this.EventId] = snapshot;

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
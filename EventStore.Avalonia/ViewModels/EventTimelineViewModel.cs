using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EventStore.Avalonia.Models;

namespace EventStore.Avalonia.ViewModels;

/// <summary>
/// ViewModel for event run-of-show and timeline scheduling (UC 22).
/// </summary>
public partial class EventTimelineViewModel : ObservableObject
{
    private static readonly Dictionary<int, List<TimelineSlotItem>> SlotCache = new Dictionary<int, List<TimelineSlotItem>>();

    [ObservableProperty]
    private string startTimeText = "12:00";

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private string responsibleOrLocation = string.Empty;

    [ObservableProperty]
    private decimal? durationMinutes = 30m;

    [ObservableProperty]
    private string? validationMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventTimelineViewModel"/> class.
    /// </summary>
    /// <param name="eventId">The event identifier.</param>
    /// <param name="eventName">The event name.</param>
    public EventTimelineViewModel(int eventId, string eventName)
    {
        this.EventId = eventId;
        this.EventTitle = string.IsNullOrWhiteSpace(eventName) ? $"Подія #{eventId}" : eventName;
        this.LoadSavedSlots();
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
    /// Gets the collection of scheduled timeline slots.
    /// </summary>
    public ObservableCollection<TimelineSlotItem> Slots { get; } = new ObservableCollection<TimelineSlotItem>();

    /// <summary>
    /// Gets a value indicating whether there are no scheduled slots yet.
    /// </summary>
    public bool IsEmpty => this.Slots.Count == 0;

    /// <summary>
    /// Gets the formatted total duration summary text.
    /// </summary>
    public string TotalDurationText
    {
        get
        {
            int totalMinutes = this.Slots.Sum(s => s.DurationMinutes);
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            return hours > 0
                ? $"Загальна тривалість: {hours} год {minutes} хв ({this.Slots.Count} етап.)"
                : $"Загальна тривалість: {minutes} хв ({this.Slots.Count} етап.)";
        }
    }

    /// <summary>
    /// Gets the formatted estimated end time text.
    /// </summary>
    public string EstimatedEndTimeText
    {
        get
        {
            if (this.Slots.Count == 0)
            {
                return "Орієнтовне завершення: —";
            }

            var lastEnd = this.Slots.Max(s => s.EndTime);
            return $"Орієнтовне завершення: {lastEnd:hh\\:mm}";
        }
    }

    private static string GetStorageFilePath(int eventId)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "Timelines");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"event_{eventId}_timeline.json");
    }

    private static bool TryParseStartTime(string? text, out TimeSpan result)
    {
        return TimeSpan.TryParseExact(
            text?.Trim(),
            new[] { @"hh\:mm", @"h\:mm" },
            CultureInfo.InvariantCulture,
            out result);
    }

    [RelayCommand]
    private void AddSlot()
    {
        if (!TryParseStartTime(this.StartTimeText, out var parsedStart))
        {
            this.ValidationMessage = "Вкажіть коректний час початку у форматі ГГ:ХХ (наприклад, 14:30).";
            return;
        }

        if (string.IsNullOrWhiteSpace(this.Title))
        {
            this.ValidationMessage = "Введіть назву етапу або активності.";
            return;
        }

        if (!this.DurationMinutes.HasValue)
        {
            this.ValidationMessage = "Вкажіть тривалість етапу у хвилинах.";
            return;
        }

        int roundedDuration = (int)Math.Round((decimal)this.DurationMinutes.Value);
        if (roundedDuration <= 0 || roundedDuration > 1440)
        {
            this.ValidationMessage = "Тривалість має бути від 5 до 1440 хвилин.";
            return;
        }

        this.ValidationMessage = null;

        var newSlot = new TimelineSlotItem
        {
            StartTime = parsedStart,
            Title = this.Title.Trim(),
            ResponsibleOrLocation = string.IsNullOrWhiteSpace(this.ResponsibleOrLocation)
                ? "Без уточнення"
                : this.ResponsibleOrLocation.Trim(),
            DurationMinutes = roundedDuration,
        };

        this.Slots.Add(newSlot);
        this.StartTimeText = $"{newSlot.EndTime:hh\\:mm}";
        this.Title = string.Empty;
        this.ResponsibleOrLocation = string.Empty;

        this.PersistSlots();
        this.NotifySummaryChanged();
    }

    [RelayCommand]
    private void RemoveSlot(TimelineSlotItem? slot)
    {
        if (slot == null)
        {
            return;
        }

        if (this.Slots.Remove(slot))
        {
            this.PersistSlots();
            this.NotifySummaryChanged();
        }
    }

    [RelayCommand]
    private void AutoChainTimes()
    {
        if (this.Slots.Count <= 1)
        {
            return;
        }

        var ordered = this.Slots.OrderBy(s => s.StartTime).ToList();
        TimeSpan cursor = ordered[0].StartTime;

        this.Slots.Clear();
        foreach (var item in ordered)
        {
            item.StartTime = cursor;
            cursor = item.EndTime;
            this.Slots.Add(item);
        }

        this.StartTimeText = $"{cursor:hh\\:mm}";
        this.PersistSlots();
        this.NotifySummaryChanged();
    }

    private void LoadSavedSlots()
    {
        this.Slots.Clear();

        if (SlotCache.TryGetValue(this.EventId, out var cached) && cached.Count > 0)
        {
            foreach (var item in cached)
            {
                this.Slots.Add(item);
            }

            this.UpdateNextStartTimeFromSlots();
            this.NotifySummaryChanged();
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
            var loaded = JsonSerializer.Deserialize<List<TimelineSlotItem>>(json);
            if (loaded != null && loaded.Count > 0)
            {
                SlotCache[this.EventId] = loaded;
                foreach (var item in loaded)
                {
                    this.Slots.Add(item);
                }

                this.UpdateNextStartTimeFromSlots();
                this.NotifySummaryChanged();
            }
        }
        catch
        {
            // Ігноруємо пошкоджений файл локального кешу, щоб не блокувати відкриття вікна.
        }
    }

    private void PersistSlots()
    {
        var snapshot = this.Slots.ToList();
        SlotCache[this.EventId] = snapshot;

        try
        {
            string filePath = GetStorageFilePath(this.EventId);
            string json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }
        catch
        {
            // Ігноруємо помилку запису на диск, кеш у пам'яті все одно збережеться.
        }
    }

    private void UpdateNextStartTimeFromSlots()
    {
        if (this.Slots.Count > 0)
        {
            var lastEnd = this.Slots.Max(s => s.EndTime);
            this.StartTimeText = $"{lastEnd:hh\\:mm}";
        }
    }

    private void NotifySummaryChanged()
    {
        this.OnPropertyChanged(nameof(this.IsEmpty));
        this.OnPropertyChanged(nameof(this.TotalDurationText));
        this.OnPropertyChanged(nameof(this.EstimatedEndTimeText));
    }
}
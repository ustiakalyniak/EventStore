using System;

namespace EventStore.Avalonia.Models;

/// <summary>
/// Представляє один слот у хронологічному розкладі дня події (UC 22).
/// </summary>
public class TimelineSlotItem
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public TimeSpan StartTime { get; set; }

    public string Title { get; set; } = string.Empty;

    public string ResponsibleOrLocation { get; set; } = string.Empty;

    public int DurationMinutes { get; set; }

    public TimeSpan EndTime => StartTime.Add(TimeSpan.FromMinutes(DurationMinutes));

    public string TimeRangeDisplay => $"{StartTime:hh\\:mm} – {EndTime:hh\\:mm}";

    public string DurationDisplay => $"{DurationMinutes} хв";
}
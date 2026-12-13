using System;

namespace EventStore.Avalonia.Models;

/// <summary>
/// Represents a single change request entry in an event's change log (UC 23).
/// </summary>
public class ChangeLogItem
{
    /// <summary>
    /// Gets or sets the unique identifier of the change log entry.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the category of the requested change.
    /// </summary>
    public string Category { get; set; } = "Загальне";

    /// <summary>
    /// Gets or sets the description or reason for the change request.
    /// </summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets who requested or initiated the change.
    /// </summary>
    public string RequestedBy { get; set; } = "Організатор";

    /// <summary>
    /// Gets or sets the current review status of the change request.
    /// </summary>
    public string Status { get; set; } = "Очікує";

    /// <summary>
    /// Gets or sets the timestamp when the change request was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// Gets the formatted timestamp display string.
    /// </summary>
    public string CreatedAtDisplay => this.CreatedAt.ToString("dd.MM HH:mm");

    /// <summary>
    /// Gets the formatted header combining category and requester.
    /// </summary>
    public string MetaDisplay => $"{this.Category} • {this.RequestedBy} • {this.CreatedAtDisplay}";
}
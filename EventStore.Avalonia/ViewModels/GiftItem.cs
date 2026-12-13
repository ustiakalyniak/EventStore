using System;
using System.Globalization;

namespace EventStore.Avalonia.ViewModels;

/// <summary>
/// Represents a wish list item for an event that can be assigned to an invited guest (UC 24).
/// </summary>
public class GiftItem
{
    /// <summary>
    /// Gets or sets the unique identifier of the wish list item.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the desired gift title or description.
    /// </summary>
    public string GiftTitle { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the estimated price of the wish list item.
    /// </summary>
    public decimal EstimatedCost { get; set; }

    /// <summary>
    /// Gets or sets the name of the invited guest assigned to this item, if any.
    /// </summary>
    public string AssignedGuestName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the current status of the wish list item.
    /// </summary>
    public string Status { get; set; } = "Вільне";

    /// <summary>
    /// Gets a value indicating whether a guest is assigned to this gift.
    /// </summary>
    public bool HasAssignedGuest => !string.IsNullOrWhiteSpace(this.AssignedGuestName);

    /// <summary>
    /// Gets the formatted cost string for display.
    /// </summary>
    public string CostDisplay => $"{this.EstimatedCost.ToString("0.##", CultureInfo.InvariantCulture)} грн";

    /// <summary>
    /// Gets the formatted summary line showing assignment and estimated price.
    /// </summary>
    public string MetaDisplay
    {
        get
        {
            string guestPart = this.HasAssignedGuest
                ? $"Закріплено за: {this.AssignedGuestName}"
                : "Ще ніхто не обрав";
            return $"{guestPart}  •  Орієнтовно: {this.CostDisplay}";
        }
    }
}
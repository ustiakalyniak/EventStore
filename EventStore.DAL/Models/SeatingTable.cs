using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EventStore.DAL.Models;

/// <summary>
/// Представляє віртуальний стіл для розсадки гостей на події.
/// </summary>
public class SeatingTable
{
    /// <summary>
    /// Унікальний ідентифікатор столу.
    /// </summary>
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// ID події, до якої належить стіл.
    /// </summary>
    [ForeignKey(nameof(Event))]
    public int EventId { get; set; }

    /// <summary>
    /// Навігаційна властивість на подію.
    /// </summary>
    public Event? Event { get; set; }

    /// <summary>
    /// Назва або номер столу (наприклад, "Стіл молодят", "VIP-1").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Максимальна кількість місць за столом.
    /// </summary>
    public int Capacity { get; set; } = 6;

    /// <summary>
    /// Список гостей, які сидять за цим столом.
    /// </summary>
    public ICollection<Guest> Guests { get; set; } = new List<Guest>();
}
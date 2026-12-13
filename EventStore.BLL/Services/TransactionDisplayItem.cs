using EventStore.DAL.Models;

namespace EventStore.BLL.Services;

/// <summary>
/// Представляє транзакцію в історії платежів разом із ознакою перевищення вартості пункту плану (UC 21).
/// </summary>
public class TransactionDisplayItem
{
    public ExpenseTransaction Transaction { get; set; } = null!;

    public bool IsPlanExceeded { get; set; }

    public string? OverrunText { get; set; }
}
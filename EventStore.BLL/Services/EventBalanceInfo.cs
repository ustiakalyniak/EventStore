namespace EventStore.BLL.Services;

/// <summary>
/// Містить зведені фінансові показники події: бюджет, планову вартість, сплачені суми та залишки.
/// </summary>
public class EventBalanceInfo
{
    public decimal TotalBudget { get; set; }

    public decimal PlannedCost { get; set; }

    public decimal ActuallyPaid { get; set; }

    public decimal RemainingToPay { get; set; }

    public decimal LeftoverBudget { get; set; }
}
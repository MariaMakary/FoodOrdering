namespace Client.Web.Models.ViewModels;

public class PaymentSuccessViewModel
{
    public Guid OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateTime PaidAt { get; init; }
}

public class PaymentFailedViewModel
{
    public Guid OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public bool CanRetry { get; init; }
    public string Message { get; init; } = string.Empty;
}

namespace Admin.Web.Services;

public static class OrderErrors
{
    public static readonly ServiceError OrderNotFound =
        new(nameof(OrderNotFound), "This order doesn't exist.");

    public static readonly ServiceError CancelledByCustomer =
        new(nameof(CancelledByCustomer), "Order was cancelled by the customer.");

    public static readonly ServiceError AlreadyFinal =
        new(nameof(AlreadyFinal), "This order is already finished and can't be changed.");

    public static readonly ServiceError NotPlaced =
        new(nameof(NotPlaced), "Only a new (Placed) order can be accepted or rejected.");

    public static readonly ServiceError NoNextStatus =
        new(nameof(NoNextStatus), "Accept or reject this order first.");

    public static readonly ServiceError AwaitingOnlinePayment =
        new(nameof(AwaitingOnlinePayment), "This order is paid online and the payment hasn't arrived yet. Wait for it before accepting.");

    public static readonly ServiceError InvalidEstimate =
        new(nameof(InvalidEstimate), $"The estimated time must be between {MinEstimatedMinutes} and {MaxEstimatedMinutes} minutes.");

    public static readonly ServiceError ReasonRequired =
        new(nameof(ReasonRequired), $"Give a reason of up to {MaxReasonLength} characters.");

    public static readonly ServiceError ChangedBySomeoneElse =
        new(nameof(ChangedBySomeoneElse), "This order was just changed by someone else, please refresh.");

    public const int MinEstimatedMinutes = 5;
    public const int MaxEstimatedMinutes = 240;
    public const int MaxReasonLength = 500;
}

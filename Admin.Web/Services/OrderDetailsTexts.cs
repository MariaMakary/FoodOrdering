using System.Globalization;
using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;
using Shared.Contracts.Formatting;

namespace Admin.Web.Services;

public sealed record OrderPaymentSummary(string Method, string State, string PayState);

public static class OrderDetailsTexts
{
    public static string LocalTime(DateTime utc, TimeZoneInfo zone, DateTime nowUtc)
    {
        DateTime local = ToLocal(utc, zone);
        DateTime localNow = ToLocal(nowUtc, zone);
        string format = local.Date == localNow.Date ? "HH:mm"
            : local.Year == localNow.Year ? "d MMM HH:mm"
            : "d MMM yyyy HH:mm";
        return local.ToString(format, CultureInfo.InvariantCulture);
    }

    public static string Ago(DateTime utc, DateTime nowUtc)
    {
        TimeSpan elapsed = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc) - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (elapsed < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }

        if (elapsed < TimeSpan.FromHours(1))
        {
            return Plural.Count((int)elapsed.TotalMinutes, "minute") + " ago";
        }

        if (elapsed < TimeSpan.FromDays(1))
        {
            return Plural.Count((int)elapsed.TotalHours, "hour") + " ago";
        }

        return Plural.Count((int)elapsed.TotalDays, "day") + " ago";
    }

    public static string PlacedLine(AdminOrderDetailsViewModel order, TimeZoneInfo zone, DateTime nowUtc) =>
        string.Join(
            " · ",
            $"Placed {LocalTime(order.PlacedAt, zone, nowUtc)}",
            order.DeliveryType.ToString(),
            order.CustomerName,
            Ago(order.PlacedAt, nowUtc));

    public static OrderPaymentSummary Payment(AdminOrderDetailsViewModel order, TimeZoneInfo zone, DateTime nowUtc)
    {
        bool isPaid = order.PaymentStatus == PaymentStatus.Paid;
        string payState = PayStates.Of(isPaid, order.PaymentMethod, order.Status);
        string state = (isPaid, order.PaidAmount, order.PaidAt) switch
        {
            (true, decimal amount, DateTime paidAt) => $"Paid {Money.Format(amount)} at {LocalTime(paidAt, zone, nowUtc)}",
            (true, _, _) => "Paid",
            _ when order.PaymentMethod == PaymentMethod.Cash => "Pay on " + (order.DeliveryType == DeliveryType.Delivery ? "delivery" : "pickup"),
            _ => "Awaiting payment"
        };

        if (payState == PayStates.Refund)
        {
            state += " · " + PayStates.LabelOf(payState).ToLowerInvariant();
        }

        return new OrderPaymentSummary(order.PaymentMethod.ToString(), state, payState);
    }

    public static bool IsStaffName(string changedBy) =>
        changedBy is not (OrderDetailsMapping.CustomerName or OrderDetailsMapping.DeletedUserName);

    private static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
}

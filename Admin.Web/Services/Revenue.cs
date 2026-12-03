using System.Linq.Expressions;
using Admin.Web.Models.Entities;
using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public static class Revenue
{
    public const string Rule = "Paid orders that weren't cancelled or rejected";
    public const string Title = "Revenue (paid, not cancelled or rejected)";

    public static readonly Expression<Func<Order, bool>> CountsOrder = o =>
        o.PaymentStatus == PaymentStatus.Paid && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Rejected;

    public static bool Counts(PaymentStatus paymentStatus, OrderStatus status) =>
        paymentStatus == PaymentStatus.Paid && status is not (OrderStatus.Cancelled or OrderStatus.Rejected);
}

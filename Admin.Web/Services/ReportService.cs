using System.Globalization;
using Admin.Web.Models.Dtos;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public class ReportService(
    IReportRepository reports,
    IOptions<RestaurantOptions> restaurant,
    TimeProvider time) : IReportService
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;
    public const int TopDishesCount = 10;

    public async Task<ReportDataDto> GetReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default) =>
        (await GetExportAsync(from, to, ct)).Report;

    public async Task<ReportsViewModel> GetPageAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default) =>
        PageFor(await GetReportAsync(from, to, ct), DateOnly.FromDateTime(GetRestaurantNow()));

    public static ReportsViewModel PageFor(ReportDataDto data, DateOnly today) => new()
    {
        From = data.From,
        To = data.To,
        Summary = data.Summary,
        Periods = ReportPeriods.For(today, data.From, data.To)
    };

    public async Task<ReportExportDto> GetExportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.Value.TimeZone);
        (DateOnly first, DateOnly last) = Range(from, to, RestaurantDay.Today(time, zone).Date);
        DateTime fromUtc = RestaurantDay.StartOfDayUtc(first, zone);
        DateTime toUtc = RestaurantDay.StartOfDayUtc(last.AddDays(1), zone);

        List<ReportOrderRow> orders = await reports.GetOrdersAsync(fromUtc, toUtc, ct);
        List<DishQuantityRow> topDishes = await reports.GetTopDishesAsync(fromUtc, toUtc, TopDishesCount, ct);
        List<StatusChangeRow> changes = await reports.GetAcceptedAndReadyChangesAsync(fromUtc, toUtc, ct);

        List<ReportOrderRow> earning = orders
            .Where(o => Revenue.Counts(o.PaymentStatus, o.Status))
            .ToList();
        List<DateOnly> days = Enumerable.Range(0, last.DayNumber - first.DayNumber + 1).Select(first.AddDays).ToList();
        ILookup<DateOnly, ReportOrderRow> ordersByDay = orders.ToLookup(o => RestaurantDay.LocalDateOf(o.PlacedAt, zone));
        ILookup<DateOnly, ReportOrderRow> earningByDay = earning.ToLookup(o => RestaurantDay.LocalDateOf(o.PlacedAt, zone));
        ILookup<int, ReportOrderRow> ordersByHour = orders.ToLookup(o => RestaurantDay.LocalHourOf(o.PlacedAt, zone));
        decimal revenue = earning.Sum(o => o.Total);

        ReportDataDto report = new()
        {
            From = first,
            To = last,
            Summary = new ReportSummaryDto
            {
                TotalOrders = orders.Count,
                Revenue = revenue,
                AverageOrderValue = earning.Count == 0 ? 0m : Math.Round(revenue / earning.Count, 2),
                AveragePrepMinutes = AveragePrepMinutes(changes),
                CancellationRate = orders.Count == 0
                    ? 0
                    : Math.Round(orders.Count(o => o.Status == OrderStatus.Cancelled) / (double)orders.Count, 4)
            },
            OrdersPerDay = new ChartSeriesDto<int>
            {
                Labels = days.Select(Label).ToList(),
                Values = days.Select(d => ordersByDay[d].Count()).ToList()
            },
            OrdersPerHour = new ChartSeriesDto<int>
            {
                Labels = Enumerable.Range(0, 24).Select(h => h.ToString("00", CultureInfo.InvariantCulture)).ToList(),
                Values = Enumerable.Range(0, 24).Select(h => ordersByHour[h].Count()).ToList()
            },
            TopDishes = new ChartSeriesDto<int>
            {
                Labels = topDishes.Select(d => d.Name).ToList(),
                Values = topDishes.Select(d => d.Quantity).ToList()
            },
            RevenuePerDay = new ChartSeriesDto<decimal>
            {
                Labels = days.Select(Label).ToList(),
                Values = days.Select(d => earningByDay[d].Sum(o => o.Total)).ToList()
            },
            OrdersByStatus = new ChartSeriesDto<int>
            {
                Labels = Enum.GetValues<OrderStatus>().Select(s => s.ToString()).ToList(),
                Values = Enum.GetValues<OrderStatus>().Select(s => orders.Count(o => o.Status == s)).ToList()
            }
        };

        return new ReportExportDto
        {
            Report = report,
            Orders = orders.Select(o => new ReportOrderLineDto
            {
                OrderNumber = o.OrderNumber,
                PlacedAtLocal = TimeZoneInfo.ConvertTimeFromUtc(o.PlacedAt, zone),
                CustomerName = o.CustomerName,
                Status = o.Status,
                PaymentStatus = o.PaymentStatus,
                Total = o.Total
            }).ToList()
        };
    }

    public DateTime GetRestaurantNow() =>
        TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById(restaurant.Value.TimeZone));

    public static (DateOnly From, DateOnly To) Range(DateOnly? from, DateOnly? to, DateOnly today)
    {
        DateOnly last = RestaurantDay.Clamp(to ?? today);
        DateOnly first = RestaurantDay.Clamp(from ?? last.AddDays(-(DefaultDays - 1)));
        if (first > last)
        {
            (first, last) = (last, first);
        }

        if (last.DayNumber - first.DayNumber + 1 > MaxDays)
        {
            first = last.AddDays(-(MaxDays - 1));
        }

        return (first, last);
    }

    private static double? AveragePrepMinutes(IEnumerable<StatusChangeRow> changes)
    {
        List<double> minutes = changes
            .GroupBy(c => c.OrderId)
            .Select(order =>
            {
                DateTime? accepted = order.Where(c => c.Status == OrderStatus.Accepted).Select(c => (DateTime?)c.ChangedAt).Min();
                DateTime? ready = order.Where(c => c.Status == OrderStatus.Ready).Select(c => (DateTime?)c.ChangedAt).Min();
                return accepted is not null && ready > accepted ? (ready.Value - accepted.Value).TotalMinutes : (double?)null;
            })
            .OfType<double>()
            .ToList();

        return minutes.Count == 0 ? null : Math.Round(minutes.Average(), 1);
    }

    private static string Label(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

using Admin.Web.Data;
using Admin.Web.Models.Dtos;
using Admin.Web.Models.Entities;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class ReportServiceTests(PostgresFixture postgres)
{
    private static readonly DateOnly First = new(2026, 11, 1);
    private static readonly DateOnly Last = new(2026, 11, 3);

    [Fact]
    public async Task GetReportAsync_ShouldMatchAManualCount()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            Guid dish = await AdminOrderSeed.AddMenuItemAsync(seed);
            Guid a = await OrderAsync(seed, Utc(11, 1, 10, 30), OrderStatus.Delivered, PaymentStatus.Paid, 20.00m, dish, ("Chicken Burger", 2));
            Guid b = await OrderAsync(seed, Utc(11, 1, 22, 30), OrderStatus.Delivered, PaymentStatus.Paid, 10.00m, dish, ("Fries", 3));
            await OrderAsync(seed, Utc(11, 2, 17, 0), OrderStatus.Cancelled, PaymentStatus.Unpaid, 15.00m, dish, ("Chicken Burger", 5));
            Guid d = await OrderAsync(seed, Utc(11, 3, 9, 0), OrderStatus.Delivered, PaymentStatus.CashOnDelivery, 30.00m, dish, ("Fries", 1));
            await OrderAsync(seed, Utc(10, 31, 21, 30), OrderStatus.Delivered, PaymentStatus.Paid, 99.00m, dish, ("Fries", 9));
            await OrderAsync(seed, Utc(11, 3, 22, 30), OrderStatus.Delivered, PaymentStatus.Paid, 99.00m, dish, ("Fries", 9));
            seed.OrderStatusHistory.AddRange(
                Change(a, OrderStatus.Accepted, Utc(11, 1, 10, 32)),
                Change(a, OrderStatus.Ready, Utc(11, 1, 10, 52)),
                Change(b, OrderStatus.Accepted, Utc(11, 1, 22, 31)),
                Change(b, OrderStatus.Ready, Utc(11, 1, 22, 41)),
                Change(d, OrderStatus.Accepted, Utc(11, 3, 9, 1)));
            await seed.SaveChangesAsync();
        }

        ReportDataDto report = await ReportAsync(connectionString, First, Last);

        report.From.ShouldBe(First);
        report.To.ShouldBe(Last);
        report.Summary.TotalOrders.ShouldBe(4);
        report.Summary.Revenue.ShouldBe(30.00m);
        report.Summary.AverageOrderValue.ShouldBe(15.00m);
        report.Summary.AveragePrepMinutes.ShouldBe(15.0);
        report.Summary.CancellationRate.ShouldBe(0.25);
        report.OrdersPerDay.Labels.ShouldBe(["2026-11-01", "2026-11-02", "2026-11-03"]);
        report.OrdersPerDay.Values.ShouldBe([1, 2, 1]);
        report.RevenuePerDay.Values.ShouldBe([20.00m, 10.00m, 0m]);
        report.OrdersPerHour.Labels.Count.ShouldBe(24);
        report.OrdersPerHour.Labels[0].ShouldBe("00");
        int[] expectedPerHour = new int[24];
        expectedPerHour[0] = 1;
        expectedPerHour[11] = 1;
        expectedPerHour[12] = 1;
        expectedPerHour[19] = 1;
        report.OrdersPerHour.Values.ShouldBe(expectedPerHour);
        report.TopDishes.Labels.ShouldBe(["Fries", "Chicken Burger"]);
        report.TopDishes.Values.ShouldBe([4, 2]);
        report.OrdersByStatus.Values[report.OrdersByStatus.Labels.ToList().IndexOf("Delivered")].ShouldBe(3);
        report.OrdersByStatus.Values[report.OrdersByStatus.Labels.ToList().IndexOf("Cancelled")].ShouldBe(1);
        report.OrdersByStatus.Values.Sum().ShouldBe(4);
    }

    [Fact]
    public async Task GetReportAsync_ShouldReturnZerosNotErrors_WhenTheRangeHasNoOrders()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();

        ReportDataDto report = await ReportAsync(connectionString, First, Last);

        report.Summary.TotalOrders.ShouldBe(0);
        report.Summary.Revenue.ShouldBe(0m);
        report.Summary.AverageOrderValue.ShouldBe(0m);
        report.Summary.AveragePrepMinutes.ShouldBeNull();
        report.Summary.CancellationRate.ShouldBe(0);
        report.OrdersPerDay.Labels.Count.ShouldBe(3);
        report.OrdersPerDay.Values.ShouldAllBe(v => v == 0);
        report.RevenuePerDay.Values.ShouldAllBe(v => v == 0m);
        report.OrdersPerHour.Values.ShouldAllBe(v => v == 0);
        report.TopDishes.Labels.ShouldBeEmpty();
        report.OrdersByStatus.Values.ShouldAllBe(v => v == 0);
    }

    [Fact]
    public async Task GetReportAsync_ShouldUseTheLast30DaysUpToTodayInBeirut_WhenNoRangeIsGiven()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();

        ReportDataDto report = await ReportAsync(connectionString, null, null);

        report.To.ShouldBe(new DateOnly(2026, 11, 30));
        report.From.ShouldBe(new DateOnly(2026, 11, 1));
        report.OrdersPerDay.Labels.Count.ShouldBe(30);
    }

    private async Task<ReportDataDto> ReportAsync(string connectionString, DateOnly? from, DateOnly? to)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var service = new ReportService(
            new ReportRepository(context),
            MsOptions.Create(new RestaurantOptions { TimeZone = "Asia/Beirut" }),
            new NowProvider(new DateTimeOffset(2026, 11, 29, 23, 30, 0, TimeSpan.Zero)));
        return await service.GetReportAsync(from, to);
    }

    private static DateTime Utc(int month, int day, int hour, int minute) =>
        new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    private static OrderStatusHistory Change(Guid orderId, OrderStatus status, DateTime changedAt) => new()
    {
        Id = Guid.NewGuid(),
        OrderId = orderId,
        Status = status,
        ChangedAt = changedAt
    };

    private static async Task<Guid> OrderAsync(
        AdminDbContext context,
        DateTime placedAt,
        OrderStatus status,
        PaymentStatus paymentStatus,
        decimal total,
        Guid menuItemId,
        (string Name, int Quantity) item)
    {
        Order order = await AdminOrderSeed.AddOrderAsync(context, status);
        await context.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.PlacedAt, placedAt)
            .SetProperty(o => o.PaymentStatus, paymentStatus)
            .SetProperty(o => o.Total, total));
        context.OrderItems.Add(new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            MenuItemId = menuItemId,
            Name = item.Name,
            UnitPrice = 1m,
            Quantity = item.Quantity
        });
        await context.SaveChangesAsync();
        return order.Id;
    }

    private sealed class NowProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

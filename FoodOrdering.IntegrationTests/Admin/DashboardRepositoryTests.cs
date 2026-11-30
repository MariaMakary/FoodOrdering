using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Repositories;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class DashboardRepositoryTests(PostgresFixture postgres)
{
    private static readonly DateTime DayStart = new(2026, 11, 29, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime DayEnd = DayStart.AddDays(1);

    [Fact]
    public async Task Queries_ShouldMatchTheDatabase()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            Guid menuItemId = await AdminOrderSeed.AddMenuItemAsync(seed);
            Order paidToday = await SeedAsync(seed, OrderStatus.Delivered, PaymentStatus.Paid, DayStart.AddHours(1), 20m);
            Order unpaidToday = await SeedAsync(seed, OrderStatus.Placed, PaymentStatus.Unpaid, DayStart.AddHours(2), 15m);
            Order lateToday = await SeedAsync(seed, OrderStatus.Placed, PaymentStatus.Paid, DayEnd.AddMinutes(-1), 10m);
            await SeedAsync(seed, OrderStatus.Rejected, PaymentStatus.Paid, DayStart.AddHours(3), 99m);
            await SeedAsync(seed, OrderStatus.Placed, PaymentStatus.Paid, DayStart.AddMinutes(-1), 50m);
            await SeedAsync(seed, OrderStatus.Delivered, PaymentStatus.Paid, DayEnd, 70m);
            seed.Ratings.AddRange(
                Rating(paidToday.Id, menuItemId, 5),
                Rating(unpaidToday.Id, menuItemId, 4),
                Rating(lateToday.Id, menuItemId, 4));
            await seed.SaveChangesAsync();
        }

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var dashboard = new DashboardRepository(context);

        (await dashboard.CountPlacedBetweenAsync(DayStart, DayEnd)).ShouldBe(4);
        (await dashboard.SumPaidRevenueBetweenAsync(DayStart, DayEnd)).ShouldBe(30m);
        (await dashboard.CountPendingAsync()).ShouldBe(3);
        (await dashboard.AverageStarsAsync()).ShouldNotBeNull().ShouldBe(13 / 3.0, 0.0001);
        List<Order> latest = await dashboard.GetLatestAsync(2);
        latest.Select(o => o.PlacedAt).ShouldBe([DayEnd, DayEnd.AddMinutes(-1)]);
    }

    [Fact]
    public async Task Queries_ShouldReturnZerosAndNoRating_WhenTheDatabaseIsEmpty()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var dashboard = new DashboardRepository(context);

        (await dashboard.CountPlacedBetweenAsync(DayStart, DayEnd)).ShouldBe(0);
        (await dashboard.SumPaidRevenueBetweenAsync(DayStart, DayEnd)).ShouldBe(0m);
        (await dashboard.CountPendingAsync()).ShouldBe(0);
        (await dashboard.AverageStarsAsync()).ShouldBeNull();
        (await dashboard.GetLatestAsync(5)).ShouldBeEmpty();
    }

    private static async Task<Order> SeedAsync(
        AdminDbContext context, OrderStatus status, PaymentStatus paymentStatus, DateTime placedAt, decimal total)
    {
        Order order = await AdminOrderSeed.AddOrderAsync(context, status);
        await context.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.PaymentStatus, paymentStatus)
            .SetProperty(o => o.PlacedAt, placedAt)
            .SetProperty(o => o.Total, total));
        return order;
    }

    private static Rating Rating(Guid orderId, Guid menuItemId, int stars) => new()
    {
        Id = Guid.NewGuid(),
        OrderId = orderId,
        MenuItemId = menuItemId,
        CustomerName = "Sara Haddad",
        Stars = stars,
        RatedAt = DayStart.AddHours(5)
    };
}

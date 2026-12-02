using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class OrderRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetActiveAsync_ShouldReturnOnlyActiveOrdersWithTheirItemsAndExtrasOldestFirst()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid menuItemId;
        List<Guid> expected = [];
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            menuItemId = await AdminOrderSeed.AddMenuItemAsync(context);
            Order newest = await AdminOrderSeed.AddOrderAsync(context, OrderStatus.Placed);
            Order oldest = await AdminOrderSeed.AddOrderAsync(context, OrderStatus.Ready);
            Order middle = await AdminOrderSeed.AddOrderAsync(context, OrderStatus.OutForDelivery);
            foreach (OrderStatus final in new[] { OrderStatus.Delivered, OrderStatus.Rejected, OrderStatus.Cancelled })
            {
                await AdminOrderSeed.AddOrderAsync(context, final);
            }

            await SetPlacedAtAsync(context, oldest.Id, AdminOrderSeed.PlacedAt.AddMinutes(-30));
            await SetPlacedAtAsync(context, middle.Id, AdminOrderSeed.PlacedAt.AddMinutes(-10));
            context.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = newest.Id,
                MenuItemId = menuItemId,
                Name = "Chicken Burger",
                UnitPrice = 9.50m,
                Quantity = 2,
                Extras = [new OrderItemExtra { Id = Guid.NewGuid(), Name = "Extra cheese", Price = 1.00m }]
            });
            await context.SaveChangesAsync();
            expected = [oldest.Id, middle.Id, newest.Id];
        }

        await using AdminDbContext readContext = postgres.NewDbContext<AdminDbContext>(connectionString);
        List<Order> active = await new OrderRepository(readContext).GetActiveAsync(OrderCards.ActiveStatuses);

        active.Select(o => o.Id).ShouldBe(expected);
        OrderItem item = active[^1].Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBe(2);
        item.Extras.ShouldHaveSingleItem().Name.ShouldBe("Extra cheese");
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldThrowAConcurrencyError_WhenAnotherContextChangedTheSameOrderFirst()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid orderId;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            orderId = (await AdminOrderSeed.AddOrderAsync(seed, OrderStatus.Placed)).Id;
        }

        await using AdminDbContext first = postgres.NewDbContext<AdminDbContext>(connectionString);
        await using AdminDbContext second = postgres.NewDbContext<AdminDbContext>(connectionString);
        Order firstCopy = await first.Orders.SingleAsync(o => o.Id == orderId);
        Order secondCopy = await second.Orders.SingleAsync(o => o.Id == orderId);

        firstCopy.Status = OrderStatus.Accepted;
        await first.SaveChangesAsync();
        secondCopy.Status = OrderStatus.Rejected;

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task TrySaveChangesAsync_ShouldReturnFalseAndKeepTheFirstChange_WhenAnotherContextChangedTheSameOrderFirst()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid orderId;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            orderId = (await AdminOrderSeed.AddOrderAsync(seed, OrderStatus.Placed)).Id;
        }

        await using AdminDbContext first = postgres.NewDbContext<AdminDbContext>(connectionString);
        await using AdminDbContext second = postgres.NewDbContext<AdminDbContext>(connectionString);
        var firstRepository = new OrderRepository(first);
        var secondRepository = new OrderRepository(second);
        Order firstCopy = (await firstRepository.GetOrderAsync(orderId))!;
        Order secondCopy = (await secondRepository.GetOrderAsync(orderId))!;

        firstCopy.Status = OrderStatus.Accepted;
        (await firstRepository.TrySaveChangesAsync()).ShouldBeTrue();
        secondCopy.Status = OrderStatus.Rejected;
        (await secondRepository.TrySaveChangesAsync()).ShouldBeFalse();

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.Orders.SingleAsync(o => o.Id == orderId)).Status.ShouldBe(OrderStatus.Accepted);
    }

    private static Task SetPlacedAtAsync(AdminDbContext context, Guid orderId, DateTime placedAt) =>
        context.Orders.Where(o => o.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.PlacedAt, placedAt));
}

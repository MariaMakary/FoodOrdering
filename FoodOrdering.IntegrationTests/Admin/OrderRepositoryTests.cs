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
    public async Task GetActiveAsync_ShouldReturnOnlyActiveOrdersWithTheirItemsOldestFirst()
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
                Quantity = 2
            });
            await context.SaveChangesAsync();
            expected = [oldest.Id, middle.Id, newest.Id];
        }

        await using AdminDbContext readContext = postgres.NewDbContext<AdminDbContext>(connectionString);
        List<Order> active = await new OrderRepository(readContext).GetActiveAsync(OrderCards.ActiveStatuses);

        active.Select(o => o.Id).ShouldBe(expected);
        active.Last().Items.ShouldHaveSingleItem().Quantity.ShouldBe(2);
    }

    private static Task SetPlacedAtAsync(AdminDbContext context, Guid orderId, DateTime placedAt) =>
        context.Orders.Where(o => o.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.PlacedAt, placedAt));
}

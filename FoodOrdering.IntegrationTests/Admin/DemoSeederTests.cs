using Admin.Web;
using Admin.Web.Data;
using Admin.Web.Models.Identity;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Contracts.Enums;
using Shared.Contracts.Seed;
using Shouldly;
using Admin.Web.Options;
using Client.Web;
using ClientDbContext = Client.Web.Data.ClientDbContext;
using ClientDemoSeeder = Client.Web.Data.DemoSeeder;
using ClientIdentitySeeder = Client.Web.Data.IdentitySeeder;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class DemoSeederTests(PostgresFixture postgres)
{
    [Fact]
    public async Task SeedAsync_ShouldLeaveTheSameRowCounts_WhenItRunsTwice()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        bool first = await DemoSeeder.SeedAsync(services);
        RowCounts afterFirst = await CountAsync(connectionString);
        bool second = await DemoSeeder.SeedAsync(services);
        RowCounts afterSecond = await CountAsync(connectionString);

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        afterSecond.ShouldBe(afterFirst);
        afterFirst.Categories.ShouldBe(DemoMenu.Categories.Count);
        afterFirst.Dishes.ShouldBe(DemoMenu.Dishes.Count);
        afterFirst.Orders.ShouldBeInRange(130, 170);
        afterFirst.Ratings.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task SeedAsync_ShouldRecordTheStaffChangesAndPayTheDeliveredOrders()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        await DemoSeeder.SeedAsync(services);

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        Guid staffId = await context.Users.Where(u => u.Email == "staff@demo.com").Select(u => u.Id).SingleAsync();
        (await context.OrderStatusHistory.Where(h => h.Status == OrderStatus.Accepted).AllAsync(h => h.ChangedByUserId == staffId))
            .ShouldBeTrue();
        (await context.OrderStatusHistory.Where(h => h.Status == OrderStatus.Placed).AllAsync(h => h.ChangedByUserId == null))
            .ShouldBeTrue();
        (await context.Orders.Where(o => o.Status == OrderStatus.Delivered).AllAsync(o => o.PaymentStatus == PaymentStatus.Paid))
            .ShouldBeTrue();
        (await context.Orders.Where(o => o.Status != OrderStatus.Delivered).AnyAsync(o => o.PaymentStatus == PaymentStatus.Paid))
            .ShouldBeFalse();
        (await context.Ratings.AllAsync(r => r.RatedAt < DateTime.UtcNow && r.Order.Status == OrderStatus.Delivered))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task SeedAsync_ShouldWriteTheSameMenuAndOrdersAsTheClient()
    {
        string adminConnection = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        string clientConnection = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider adminServices = await NewServicesAsync(adminConnection);
        await using ServiceProvider clientServices = await NewClientServicesAsync(clientConnection);

        await DemoSeeder.SeedAsync(adminServices);
        await ClientDemoSeeder.SeedAsync(clientServices);

        await using AdminDbContext admin = postgres.NewDbContext<AdminDbContext>(adminConnection);
        await using ClientDbContext client =
            postgres.NewDbContext<ClientDbContext>(clientConnection);
        var adminOrders = await admin.Orders
            .OrderBy(o => o.OrderNumber)
            .Select(o => new { o.Id, o.OrderNumber, o.CustomerId, o.Status, o.Total, Items = o.Items.Count })
            .ToListAsync();
        var clientOrders = await client.Orders
            .OrderBy(o => o.OrderNumber)
            .Select(o => new { o.Id, o.OrderNumber, o.CustomerId, o.Status, o.Total, Items = o.Items.Count })
            .ToListAsync();
        clientOrders.ShouldBe(adminOrders);
        (await client.MenuItems.OrderBy(m => m.Id).Select(m => m.Id).ToListAsync())
            .ShouldBe(await admin.MenuItems.OrderBy(m => m.Id).Select(m => m.Id).ToListAsync());
        (await client.Ratings.OrderBy(r => r.Id).Select(r => r.Id).ToListAsync())
            .ShouldBe(await admin.Ratings.OrderBy(r => r.Id).Select(r => r.Id).ToListAsync());
    }

    private async Task<RowCounts> CountAsync(string connectionString)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return new RowCounts(
            await context.Categories.CountAsync(),
            await context.MenuItems.CountAsync(),
            await context.Orders.CountAsync(),
            await context.Ratings.CountAsync());
    }

    private static async Task<ServiceProvider> NewServicesAsync(string connectionString)
    {
        ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Seed:DemoPassword"] = "Demo1234",
                    ["Restaurant:TimeZone"] = "Asia/Beirut"
                })
                .Build())
            .AddDbContext<AdminDbContext>(options => options.UseNpgsql(connectionString))
            .AddAdminIdentity()
            .AddOptions<RestaurantOptions>().BindConfiguration(RestaurantOptions.SectionName).Services
            .BuildServiceProvider();
        await IdentitySeeder.SeedRolesAsync(services);
        await IdentitySeeder.SeedDemoUsersAsync(services);
        return services;
    }

    private static async Task<ServiceProvider> NewClientServicesAsync(string connectionString)
    {
        ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Seed:DemoPassword"] = "Demo1234",
                    ["Seed:MenuPhotoBaseUrl"] = "http://localhost:5115"
                })
                .Build())
            .AddDbContext<ClientDbContext>(options => options.UseNpgsql(connectionString))
            .AddClientIdentity()
            .Configure<global::Client.Web.Options.RestaurantOptions>(o => o.TimeZone = "Asia/Beirut")
            .BuildServiceProvider();
        await ClientIdentitySeeder.SeedRolesAsync(services);
        return services;
    }

    private sealed record RowCounts(int Categories, int Dishes, int Orders, int Ratings);
}

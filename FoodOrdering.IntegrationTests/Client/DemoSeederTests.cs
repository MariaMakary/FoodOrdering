using Client.Web;
using Client.Web.Data;
using Client.Web.Models.Entities;
using Client.Web.Models.Identity;
using Client.Web.Options;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Contracts.Enums;
using Shared.Contracts.Seed;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Client;

[Collection(PostgresCollection.Name)]
public class DemoSeederTests(PostgresFixture postgres)
{
    private const string DemoPassword = "Demo1234";
    private const string PhotoBaseUrl = "http://localhost:5115";

    [Fact]
    public async Task SeedAsync_ShouldLeaveTheSameRowCounts_WhenItRunsTwice()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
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
        afterFirst.Customers.ShouldBe(DemoMenu.Customers.Count);
        afterFirst.Orders.ShouldBeInRange(130, 170);
        afterFirst.Ratings.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task SeedAsync_ShouldNotSeed_WhenTheMenuAlreadyHasDishes()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);
        await using (ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString))
        {
            context.Categories.Add(new Category { Id = Guid.NewGuid(), Name = "Soups", SortOrder = 1 });
            await context.SaveChangesAsync();
        }

        bool seeded = await DemoSeeder.SeedAsync(services);

        seeded.ShouldBeFalse();
        RowCounts counts = await CountAsync(connectionString);
        counts.ShouldBe(new RowCounts(1, 0, 0, 0, 0));
    }

    [Fact]
    public async Task SeedAsync_ShouldMoveTheOrderAndRatingDatesIntoThePast()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        await DemoSeeder.SeedAsync(services);

        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        var orders = await context.Orders
            .Select(o => new { o.CreatedAt, o.UpdatedAt, o.LastStatusChangedAt, PlacedAt = o.StatusHistory.Min(h => h.ChangedAt) })
            .ToListAsync();
        orders.ShouldAllBe(o => o.CreatedAt == o.PlacedAt && o.UpdatedAt == o.LastStatusChangedAt);
        orders.Min(o => o.CreatedAt).ShouldBeLessThan(DateTime.UtcNow.AddDays(-DemoOrders.Days + 1));
        orders.Max(o => o.CreatedAt).ShouldBeLessThan(DateTime.UtcNow);

        var ratings = await context.Ratings
            .Select(r => new { r.CreatedAt, DeliveredAt = r.Order.LastStatusChangedAt })
            .ToListAsync();
        ratings.ShouldAllBe(r => r.CreatedAt == r.DeliveredAt + DemoOrders.RatingDelay);
    }

    [Fact]
    public async Task SeedAsync_ShouldContinueTheOrderNumbersAfterTheSeededOrders()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        await DemoSeeder.SeedAsync(services);

        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        int orderCount = await context.Orders.CountAsync();
        long next = await context.Database
            .SqlQuery<long>($"SELECT nextval('\"OrderNumbers\"') AS \"Value\"")
            .SingleAsync();
        next.ShouldBe(DemoOrders.FirstOrderNumber + orderCount);
        (await context.Orders.AnyAsync(o => o.OrderNumber == $"{DemoOrders.OrderNumberPrefix}{next}")).ShouldBeFalse();
    }

    [Fact]
    public async Task SeedAsync_ShouldCreateCustomersWhoCanLogInWithTheDemoPassword()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        await DemoSeeder.SeedAsync(services);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        UserManager<ApplicationUser> users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser? customer = await users.FindByEmailAsync(DemoMenu.CustomerEmail(1));
        customer.ShouldNotBeNull();
        customer.Id.ShouldBe(DemoSeedIds.Customer(1));
        customer.FirstName.ShouldBe("Lara");
        (await users.CheckPasswordAsync(customer, DemoPassword)).ShouldBeTrue();
        (await users.IsInRoleAsync(customer, ClientRoles.Customer)).ShouldBeTrue();
    }

    [Fact]
    public async Task SeedAsync_ShouldPointTheDishPhotosAtTheAdminApp()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await using ServiceProvider services = await NewServicesAsync(connectionString);

        await DemoSeeder.SeedAsync(services);

        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        MenuItem margherita = await context.MenuItems.Include(m => m.Extras).SingleAsync(m => m.Name == "Margherita");
        margherita.Id.ShouldBe(DemoSeedIds.Dish("margherita"));
        margherita.PhotoUrl.ShouldBe($"{PhotoBaseUrl}{DemoMenu.PhotoFolder}margherita.jpg");
        margherita.Extras.Count.ShouldBe(2);
        (await context.Orders.CountAsync(o => o.PaymentMethod == PaymentMethod.Online && o.Status == OrderStatus.Delivered))
            .ShouldBe(await context.Payments.CountAsync());
    }

    private async Task<RowCounts> CountAsync(string connectionString)
    {
        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        return new RowCounts(
            await context.Categories.CountAsync(),
            await context.MenuItems.CountAsync(),
            await context.Users.CountAsync(),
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
                    ["Seed:DemoPassword"] = DemoPassword,
                    ["Seed:MenuPhotoBaseUrl"] = PhotoBaseUrl + "/"
                })
                .Build())
            .AddDbContext<ClientDbContext>(options => options.UseNpgsql(connectionString))
            .AddClientIdentity()
            .Configure<RestaurantOptions>(o => o.TimeZone = "Asia/Beirut")
            .BuildServiceProvider();
        await IdentitySeeder.SeedRolesAsync(services);
        return services;
    }

    private sealed record RowCounts(int Categories, int Dishes, int Customers, int Orders, int Ratings);
}

using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class MenuServiceTests(PostgresFixture postgres)
{
    private const string PhotoBaseUrl = "http://localhost:5115";

    [Fact]
    public async Task UpdateMenuItemAsync_ShouldSaveTheChangeAndOneMenuItemUpdatedMessage()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, MenuItem burger) = await SeedDishAsync(connectionString);

        ServiceResult result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            MenuItemFormViewModel form = FormFor(burger, burgers.Id);
            form.Name = "Double Chicken Burger";
            form.Price = 12.00m;
            result = await NewService(context).UpdateMenuItemAsync(form);
        }

        result.Succeeded.ShouldBeTrue();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        MenuItem saved = await check.MenuItems.SingleAsync();
        saved.Name.ShouldBe("Double Chicken Burger");
        saved.Price.ShouldBe(12.00m);
        MenuItemUpdated message = (await OutboxMessagesAsync(check)).ShouldHaveSingleItem();
        message.Action.ShouldBe(MenuItemAction.Updated);
        message.MenuItemId.ShouldBe(burger.Id);
        message.Name.ShouldBe("Double Chicken Burger");
        message.Price.ShouldBe(12.00m);
        message.Category.ShouldNotBeNull().Name.ShouldBe("Burgers");
        message.Extras.ShouldHaveSingleItem().Name.ShouldBe("Extra cheese");
    }

    [Fact]
    public async Task UpdateMenuItemAsync_ShouldKeepExtraIdsAddNewOnesAndDeleteMissingOnes()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, MenuItem burger) = await SeedDishAsync(connectionString, "Extra cheese", "Bacon");
        Guid cheeseId = burger.Extras.Single(e => e.Name == "Extra cheese").Id;

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            MenuItemFormViewModel form = FormFor(burger, burgers.Id);
            form.Extras =
            [
                new MenuItemExtraFormViewModel { Id = cheeseId, Name = "Cheddar", Price = 1.25m },
                new MenuItemExtraFormViewModel { Name = "Jalapenos", Price = 0.75m },
                new MenuItemExtraFormViewModel { Name = "  ", Price = 0m }
            ];
            (await NewService(context).UpdateMenuItemAsync(form)).Succeeded.ShouldBeTrue();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        List<MenuItemExtra> extras = await check.MenuItemExtras.OrderBy(e => e.Name).ToListAsync();
        extras.Select(e => e.Name).ShouldBe(["Cheddar", "Jalapenos"]);
        extras[0].Id.ShouldBe(cheeseId);
        extras[0].Price.ShouldBe(1.25m);
        MenuItemUpdated message = (await OutboxMessagesAsync(check)).ShouldHaveSingleItem();
        message.Extras.Select(e => e.Id).ShouldBe(extras.Select(e => e.Id), ignoreOrder: true);
    }

    [Fact]
    public async Task UpdateMenuItemAsync_ShouldRefuseAndSaveNothing_WhenAnExtraBelongsToAnotherDish()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, MenuItem burger) = await SeedDishAsync(connectionString);

        ServiceResult result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            MenuItemFormViewModel form = FormFor(burger, burgers.Id);
            form.Name = "Renamed";
            form.Extras = [new MenuItemExtraFormViewModel { Id = Guid.NewGuid(), Name = "Stolen", Price = 1m }];
            result = await NewService(context).UpdateMenuItemAsync(form);
        }

        result.Error.ShouldBe(MenuErrors.ExtraNotFound);
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.MenuItems.SingleAsync()).Name.ShouldBe("Chicken Burger");
        (await OutboxMessagesAsync(check)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateMenuItemAsync_ShouldSaveTheDishWithItsExtrasAndOneCreatedMessage()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Category burgers = await SeedCategoryAsync(connectionString, "Burgers", 1);

        ServiceResult<Guid> result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            result = await NewService(context).CreateMenuItemAsync(new MenuItemFormViewModel
            {
                Name = "  Halloumi Burger ",
                Description = "  ",
                Price = 9.00m,
                CategoryId = burgers.Id,
                IsVegetarian = true,
                Extras = [new MenuItemExtraFormViewModel { Name = "Extra halloumi", Price = 2m }]
            });
        }

        result.Succeeded.ShouldBeTrue();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        MenuItem saved = await check.MenuItems.Include(m => m.Extras).SingleAsync();
        saved.Id.ShouldBe(result.Value);
        saved.Name.ShouldBe("Halloumi Burger");
        saved.Description.ShouldBeNull();
        saved.IsVegetarian.ShouldBeTrue();
        saved.IsAvailable.ShouldBeTrue();
        MenuItemUpdated message = (await OutboxMessagesAsync(check)).ShouldHaveSingleItem();
        message.Action.ShouldBe(MenuItemAction.Created);
        message.MenuItemId.ShouldBe(saved.Id);
        message.Category.ShouldBe(new CategoryDto { Id = burgers.Id, Name = "Burgers", SortOrder = 1 });
        message.Extras.ShouldHaveSingleItem().Id.ShouldBe(saved.Extras.Single().Id);
        message.PhotoUrl.ShouldBeNull();
    }

    [Fact]
    public async Task GetMenuItemsAsync_ShouldFilterByCategoryAndNameAndCountEveryDishThatIsNotDeleted()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, MenuItem chicken) = await SeedDishAsync(connectionString, "Extra cheese", "Bacon");
        MenuItem beef = await SeedDishInAsync(connectionString, burgers.Id, "Beef Burger", deleted: false);
        await SeedDishInAsync(connectionString, burgers.Id, "Old Chicken Wrap", deleted: true);
        Category drinks = await SeedCategoryAsync(connectionString, "Drinks", 6);
        await SeedDishInAsync(connectionString, drinks.Id, "Chicken Soup", deleted: false);

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (await NewService(context).ToggleAvailabilityAsync(beef.Id)).Succeeded.ShouldBeTrue();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        MenuService menu = NewService(check);
        MenuItemListViewModel filtered = await menu.GetMenuItemsAsync(burgers.Id, " CHICKEN ");
        MenuItemListViewModel all = await menu.GetMenuItemsAsync(null, null);

        MenuItemDetailsViewModel found = filtered.Items.ShouldHaveSingleItem();
        found.Id.ShouldBe(chicken.Id);
        found.Extras.Select(e => e.Name).ShouldBe(["Bacon", "Extra cheese"]);
        filtered.DishCount.ShouldBe(3);
        filtered.SoldOutCount.ShouldBe(1);
        all.Items.Select(i => i.Name).ShouldBe(["Beef Burger", "Chicken Burger", "Chicken Soup"]);
    }

    [Fact]
    public async Task ToggleAvailabilityAsync_ShouldMarkTheDishSoldOutAndQueueAnUpdatedMessage()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (_, MenuItem burger) = await SeedDishAsync(connectionString);

        ServiceResult<bool> result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            result = await NewService(context).ToggleAvailabilityAsync(burger.Id);
        }

        result.Value.ShouldBeFalse();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.MenuItems.SingleAsync()).IsAvailable.ShouldBeFalse();
        MenuItemUpdated message = (await OutboxMessagesAsync(check)).ShouldHaveSingleItem();
        message.Action.ShouldBe(MenuItemAction.Updated);
        message.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteMenuItemAsync_ShouldKeepTheRowAsDeletedAndQueueADeletedMessage()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (_, MenuItem burger) = await SeedDishAsync(connectionString);

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            MenuService menu = NewService(context);
            (await menu.DeleteMenuItemAsync(burger.Id)).Succeeded.ShouldBeTrue();
            (await menu.GetMenuItemAsync(burger.Id)).ShouldBeNull();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.MenuItems.SingleAsync()).IsDeleted.ShouldBeTrue();
        MenuItemUpdated message = (await OutboxMessagesAsync(check)).ShouldHaveSingleItem();
        message.Action.ShouldBe(MenuItemAction.Deleted);
        message.MenuItemId.ShouldBe(burger.Id);
        message.Name.ShouldBeNull();
        message.Category.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateCategoryAsync_ShouldQueueOneMessagePerDishThatIsNotDeleted_WhenTheCategoryIsRenamed()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, MenuItem chicken) = await SeedDishAsync(connectionString);
        MenuItem beef = await SeedDishInAsync(connectionString, burgers.Id, "Beef Burger", deleted: false);
        await SeedDishInAsync(connectionString, burgers.Id, "Old Burger", deleted: true);

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            ServiceResult result = await NewService(context).UpdateCategoryAsync(
                new CategoryViewModel { Id = burgers.Id, Name = "Grill", SortOrder = 3 });
            result.Succeeded.ShouldBeTrue();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.Categories.SingleAsync()).Name.ShouldBe("Grill");
        List<MenuItemUpdated> messages = await OutboxMessagesAsync(check);
        messages.Select(m => m.MenuItemId).ShouldBe([chicken.Id, beef.Id], ignoreOrder: true);
        messages.ShouldAllBe(m => m.Category!.Name == "Grill" && m.Category.SortOrder == 3);
    }

    [Fact]
    public async Task UpdateCategoryAsync_ShouldQueueNothing_WhenTheNameAndPositionDidNotChange()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, _) = await SeedDishAsync(connectionString);

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            ServiceResult result = await NewService(context).UpdateCategoryAsync(
                new CategoryViewModel { Id = burgers.Id, Name = " Burgers ", SortOrder = burgers.SortOrder });
            result.Succeeded.ShouldBeTrue();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await OutboxMessagesAsync(check)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateCategoryAsync_ShouldRefuse_WhenTheNameIsTakenInAnotherCase()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await SeedCategoryAsync(connectionString, "Burgers", 1);

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        ServiceResult<Guid> result = await NewService(context).CreateCategoryAsync(new CategoryViewModel { Name = "burgers" });

        result.Error.ShouldBe(MenuErrors.CategoryNameTaken);
    }

    [Fact]
    public async Task DeleteCategoryAsync_ShouldRefuse_WhenTheCategoryHasDishes()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        (Category burgers, _) = await SeedDishAsync(connectionString);

        ServiceResult result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            result = await NewService(context).DeleteCategoryAsync(burgers.Id);
        }

        result.Error.ShouldBe(MenuErrors.CategoryHasDishes);
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.Categories.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task DeleteCategoryAsync_ShouldRefuse_WhenOnlyDeletedDishesAreLeft()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Category drinks = await SeedCategoryAsync(connectionString, "Drinks", 6);
        await SeedDishInAsync(connectionString, drinks.Id, "Old Lemonade", deleted: true);

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        ServiceResult result = await NewService(context).DeleteCategoryAsync(drinks.Id);

        result.Error.ShouldBe(MenuErrors.CategoryHasOldDishes);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task GetCategoryAsync_ShouldSayWhetherOldDishesBlockTheDelete_WhenTheCategoryHasNoActiveDishes(
        bool withDeletedDish, bool expected)
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Category drinks = await SeedCategoryAsync(connectionString, "Drinks", 6);
        if (withDeletedDish)
        {
            await SeedDishInAsync(connectionString, drinks.Id, "Old Lemonade", deleted: true);
        }

        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        CategoryViewModel? model = await NewService(context).GetCategoryAsync(drinks.Id);

        model!.DishCount.ShouldBe(0);
        model.HasOldDishes.ShouldBe(expected);
    }

    [Fact]
    public async Task DeleteCategoryAsync_ShouldDeleteTheCategory_WhenItHasNoDishes()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Category drinks = await SeedCategoryAsync(connectionString, "Drinks", 6);

        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (await NewService(context).DeleteCategoryAsync(drinks.Id)).Succeeded.ShouldBeTrue();
        }

        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.Categories.AnyAsync()).ShouldBeFalse();
    }

    private static MenuService NewService(AdminDbContext context) =>
        new(
            new CategoryRepository(context),
            new MenuItemRepository(context),
            Substitute.For<IMenuPhotoStorage>(),
            new EfOutbox<AdminDbContext>(context),
            MsOptions.Create(new MenuOptions { PhotoBaseUrl = PhotoBaseUrl }),
            NullLogger<MenuService>.Instance);

    private static MenuItemFormViewModel FormFor(MenuItem item, Guid categoryId) => new()
    {
        Id = item.Id,
        Name = item.Name,
        Description = item.Description,
        Price = item.Price,
        CategoryId = categoryId,
        IsVegetarian = item.IsVegetarian,
        IsAvailable = item.IsAvailable,
        Extras = item.Extras.Select(e => new MenuItemExtraFormViewModel { Id = e.Id, Name = e.Name, Price = e.Price }).ToList()
    };

    private static async Task<List<MenuItemUpdated>> OutboxMessagesAsync(AdminDbContext context) =>
        (await context.Set<OutboxMessage>().ToListAsync()).Select(m => m.ToMessage()).Cast<MenuItemUpdated>().ToList();

    private async Task<Category> SeedCategoryAsync(string connectionString, string name, int sortOrder)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var category = new Category { Id = Guid.NewGuid(), Name = name, SortOrder = sortOrder };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    private async Task<(Category Category, MenuItem Dish)> SeedDishAsync(string connectionString, params string[] extras)
    {
        Category category = await SeedCategoryAsync(connectionString, "Burgers", 1);
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var dish = new MenuItem
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            Name = "Chicken Burger",
            Price = 9.50m,
            Extras = (extras.Length == 0 ? ["Extra cheese"] : extras)
                .Select(name => new MenuItemExtra { Id = Guid.NewGuid(), Name = name, Price = 1m })
                .ToList()
        };
        context.MenuItems.Add(dish);
        await context.SaveChangesAsync();
        return (category, dish);
    }

    private async Task<MenuItem> SeedDishInAsync(string connectionString, Guid categoryId, string name, bool deleted)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        var dish = new MenuItem { Id = Guid.NewGuid(), CategoryId = categoryId, Name = name, Price = 5m, IsDeleted = deleted };
        context.MenuItems.Add(dish);
        await context.SaveChangesAsync();
        return dish;
    }
}

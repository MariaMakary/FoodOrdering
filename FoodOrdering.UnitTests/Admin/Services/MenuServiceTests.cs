using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Persistence.Outbox;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.UnitTests.Admin.Services;

public class MenuServiceTests
{
    private const long MaxPhotoBytes = 3 * 1024 * 1024;

    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IMenuItemRepository _menuItems = Substitute.For<IMenuItemRepository>();
    private readonly MenuService _service;
    private readonly Category _burgers = new() { Id = Guid.NewGuid(), Name = "Burgers", SortOrder = 1 };
    private readonly Category _drinks = new() { Id = Guid.NewGuid(), Name = "Drinks", SortOrder = 2 };

    public MenuServiceTests()
    {
        _service = new MenuService(
            _categories,
            _menuItems,
            Substitute.For<IMenuPhotoStorage>(),
            Substitute.For<IOutbox>(),
            MsOptions.Create(new MenuOptions { PhotoBaseUrl = "http://localhost:5115", MaxPhotoBytes = MaxPhotoBytes }),
            NullLogger<MenuService>.Instance);
        _categories.GetAllAsync(Arg.Any<CancellationToken>()).Returns([_burgers, _drinks]);
        _menuItems.CountActiveAsync(Arg.Any<CancellationToken>()).Returns((9, 2));
    }

    [Fact]
    public async Task GetMenuItemsAsync_ShouldPassTheFilterOnAndCountTheWholeMenu()
    {
        _menuItems.SearchAsync(_burgers.Id, "chick", Arg.Any<CancellationToken>()).Returns([Dish("Chicken Burger", available: false)]);

        MenuItemListViewModel list = await _service.GetMenuItemsAsync(_burgers.Id, "chick");

        list.CategoryId.ShouldBe(_burgers.Id);
        list.Search.ShouldBe("chick");
        list.Items.ShouldHaveSingleItem().Name.ShouldBe("Chicken Burger");
        list.DishCount.ShouldBe(9);
        list.SoldOutCount.ShouldBe(2);
        list.Categories.Select(c => c.Text).ShouldBe(["Burgers", "Drinks"]);
        list.Categories.Select(c => c.Value).ShouldBe([_burgers.Id.ToString(), _drinks.Id.ToString()]);
    }

    [Fact]
    public async Task GetMenuItemsAsync_ShouldListEachDishWithItsExtrasByName()
    {
        _menuItems.SearchAsync(null, null, Arg.Any<CancellationToken>()).Returns([Dish("Chicken Burger", available: true, "Bacon", "Extra cheese")]);

        MenuItemListViewModel list = await _service.GetMenuItemsAsync(null, null);

        MenuItemDetailsViewModel dish = list.Items.ShouldHaveSingleItem();
        dish.CategoryName.ShouldBe("Burgers");
        dish.IsAvailable.ShouldBeTrue();
        dish.Extras.Select(e => e.Name).ShouldBe(["Bacon", "Extra cheese"]);
        dish.ExtrasText.ShouldBe("Bacon · Extra cheese");
    }

    [Fact]
    public async Task NewMenuItemFormAsync_ShouldOfferTheCategoriesAndThePhotoLimit()
    {
        MenuItemFormViewModel form = await _service.NewMenuItemFormAsync();

        form.Categories.Select(c => c.Text).ShouldBe(["Burgers", "Drinks"]);
        form.MaxPhotoBytes.ShouldBe(MaxPhotoBytes);
        form.MaxPhotoText.ShouldBe("3 MB");
        form.IsAvailable.ShouldBeTrue();
        form.Extras.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMenuItemFormAsync_ShouldKeepTheIdOfEveryExtra()
    {
        MenuItem dish = Dish("Chicken Burger", available: true, "Extra cheese", "Bacon");
        _menuItems.GetByIdAsync(dish.Id, Arg.Any<CancellationToken>()).Returns(dish);

        MenuItemFormViewModel? form = await _service.GetMenuItemFormAsync(dish.Id);

        form.ShouldNotBeNull();
        form.CategoryId.ShouldBe(_burgers.Id);
        form.MaxPhotoBytes.ShouldBe(MaxPhotoBytes);
        form.Extras.Select(e => e.Id).ShouldBe(dish.Extras.OrderBy(e => e.Name).Select(e => (Guid?)e.Id));
    }

    [Fact]
    public async Task LoadCategoryChoicesAsync_ShouldSetTheCategoriesAndThePhotoLimit_WhenTheFormIsShownAgain()
    {
        var form = new MenuItemFormViewModel { Name = "Posted dish" };

        await _service.LoadCategoryChoicesAsync(form);

        form.Categories.Count.ShouldBe(2);
        form.MaxPhotoBytes.ShouldBe(MaxPhotoBytes);
    }

    private MenuItem Dish(string name, bool available, params string[] extras)
    {
        var dish = new MenuItem
        {
            Id = Guid.NewGuid(),
            Name = name,
            Price = 9.50m,
            IsAvailable = available,
            Category = _burgers,
            CategoryId = _burgers.Id
        };
        foreach (string extra in extras)
        {
            dish.Extras.Add(new MenuItemExtra { Id = Guid.NewGuid(), MenuItemId = dish.Id, Name = extra, Price = 1m });
        }

        return dish;
    }
}

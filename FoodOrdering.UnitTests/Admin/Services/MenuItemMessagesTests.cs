using Admin.Web.Models.Entities;
using Admin.Web.Options;
using Admin.Web.Services;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class MenuItemMessagesTests
{
    private static readonly DateTime UpdatedAt = new(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Snapshot_ShouldSendTheFullPhotoUrl()
    {
        MenuItemUpdated message = MenuItemMessages.Snapshot(
            Dish("/images/menu/abc.jpg"), MenuItemAction.Updated, new MenuOptions { PhotoBaseUrl = "http://localhost:5115" }, UpdatedAt);

        message.PhotoUrl.ShouldBe("http://localhost:5115/images/menu/abc.jpg");
        message.UpdatedAt.ShouldBe(UpdatedAt);
    }

    [Fact]
    public void Snapshot_ShouldSendNoPhotoUrl_WhenTheDishHasNoPhoto()
    {
        MenuItemUpdated message = MenuItemMessages.Snapshot(Dish(null), MenuItemAction.Created, new MenuOptions(), UpdatedAt);

        message.PhotoUrl.ShouldBeNull();
    }

    [Fact]
    public void Snapshot_ShouldFailWithAClearMessage_WhenThePhotoBaseUrlIsMissing()
    {
        InvalidOperationException error = Should.Throw<InvalidOperationException>(
            () => MenuItemMessages.Snapshot(Dish("/images/menu/abc.jpg"), MenuItemAction.Updated, new MenuOptions(), UpdatedAt));

        error.Message.ShouldBe("Menu:PhotoBaseUrl is missing. Set it in appsettings.json.");
    }

    [Fact]
    public void Deleted_ShouldSendOnlyTheIdAndTheTime()
    {
        Guid id = Guid.NewGuid();

        MenuItemUpdated message = MenuItemMessages.Deleted(id, UpdatedAt);

        message.Action.ShouldBe(MenuItemAction.Deleted);
        message.MenuItemId.ShouldBe(id);
        message.Name.ShouldBeNull();
        message.Price.ShouldBeNull();
        message.Category.ShouldBeNull();
        message.Extras.ShouldBeEmpty();
    }

    private static MenuItem Dish(string? photoUrl)
    {
        var category = new Category { Id = Guid.NewGuid(), Name = "Burgers", SortOrder = 1 };
        return new MenuItem
        {
            Id = Guid.NewGuid(),
            Category = category,
            CategoryId = category.Id,
            Name = "Chicken Burger",
            Price = 9.50m,
            PhotoUrl = photoUrl
        };
    }
}

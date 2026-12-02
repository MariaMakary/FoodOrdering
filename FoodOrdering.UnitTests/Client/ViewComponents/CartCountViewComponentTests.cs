using System.Security.Claims;
using Client.Web.Models.Identity;
using Client.Web.Models.ViewModels;
using Client.Web.Services;
using Client.Web.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.ViewComponents;

public class CartCountViewComponentTests
{
    private readonly ICartService _cart = Substitute.For<ICartService>();

    [Fact]
    public async Task InvokeAsync_ShouldShowTheTotalQuantityOfTheCustomersCart()
    {
        Guid customerId = Guid.NewGuid();
        _cart.GetCartAsync(customerId, Arg.Any<CancellationToken>()).Returns(new CartViewModel
        {
            Items = [new CartItemViewModel { Quantity = 2 }, new CartItemViewModel { Quantity = 1 }]
        });

        int count = await CountAsync(Customer(customerId));

        count.ShouldBe(3);
    }

    [Fact]
    public async Task InvokeAsync_ShouldShowZero_WhenTheCartIsEmpty()
    {
        Guid customerId = Guid.NewGuid();
        _cart.GetCartAsync(customerId, Arg.Any<CancellationToken>()).Returns(new CartViewModel());

        int count = await CountAsync(Customer(customerId));

        count.ShouldBe(0);
    }

    [Fact]
    public async Task InvokeAsync_ShouldShowZeroWithoutReadingACart_WhenNobodyIsLoggedIn()
    {
        int count = await CountAsync(new ClaimsPrincipal(new ClaimsIdentity()));

        count.ShouldBe(0);
        await _cart.DidNotReceiveWithAnyArgs().GetCartAsync(default, default);
    }

    private async Task<int> CountAsync(ClaimsPrincipal user)
    {
        var component = new CartCountViewComponent(_cart)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext { HttpContext = new DefaultHttpContext { User = user } }
            }
        };

        var result = (ViewViewComponentResult)await component.InvokeAsync();
        return (int)result.ViewData!.Model!;
    }

    private static ClaimsPrincipal Customer(Guid customerId) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, customerId.ToString()), new Claim(ClaimTypes.Role, ClientRoles.Customer)],
            "Test"));
}

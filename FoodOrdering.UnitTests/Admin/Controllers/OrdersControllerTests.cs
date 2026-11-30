using Admin.Web.Controllers;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class OrdersControllerTests
{
    private readonly IOrderService _orders = Substitute.For<IOrderService>();
    private readonly OrdersController _controller;

    public OrdersControllerTests()
    {
        _controller = new OrdersController(_orders)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Fact]
    public async Task Details_ShouldReturnNotFound_WhenTheOrderDoesNotExist()
    {
        Guid id = Guid.NewGuid();
        _orders.GetDetailsAsync(id, Arg.Any<CancellationToken>()).Returns((AdminOrderDetailsViewModel?)null);

        IActionResult result = await _controller.Details(id, CancellationToken.None);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Details_ShouldShowTheOrder_WhenItExists()
    {
        var details = new AdminOrderDetailsViewModel { Id = Guid.NewGuid(), OrderNumber = "FO-1042" };
        _orders.GetDetailsAsync(details.Id, Arg.Any<CancellationToken>()).Returns(details);

        IActionResult result = await _controller.Details(details.Id, CancellationToken.None);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(details);
    }

    [Fact]
    public async Task Index_ShouldPassEveryFilterAndThePageToTheService()
    {
        var from = new DateOnly(2026, 11, 20);
        var to = new DateOnly(2026, 11, 27);
        var history = new OrderHistoryViewModel();
        _orders.GetHistoryAsync(OrderStatus.Cancelled, from, to, "sara", 3, Arg.Any<CancellationToken>()).Returns(history);

        IActionResult result = await _controller.Index(OrderStatus.Cancelled, from, to, "sara", CancellationToken.None, page: 3);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(history);
    }
}

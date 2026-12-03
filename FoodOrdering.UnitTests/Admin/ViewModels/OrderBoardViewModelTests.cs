using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class OrderBoardViewModelTests
{
    [Fact]
    public void Counts_ShouldGroupTheColumns_WhenTheBoardHasOrders()
    {
        var board = new OrderBoardViewModel
        {
            Columns =
            [
                Column(OrderStatus.Placed, 2),
                Column(OrderStatus.Accepted, 1),
                Column(OrderStatus.Preparing, 3),
                Column(OrderStatus.Ready, 4),
                Column(OrderStatus.OutForDelivery, 1)
            ]
        };

        board.WaitingCount.ShouldBe(2);
        board.InKitchenCount.ShouldBe(4);
        board.OutCount.ShouldBe(1);
    }

    private static OrderBoardColumnViewModel Column(OrderStatus status, int orders) => new()
    {
        Status = status,
        Orders = Enumerable.Range(0, orders).Select(_ => new OrderCardViewModel()).ToList()
    };
}

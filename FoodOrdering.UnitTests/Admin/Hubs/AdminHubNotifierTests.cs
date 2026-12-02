using System.Text;
using Admin.Web;
using Admin.Web.Hubs;
using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Hubs;

public class AdminHubNotifierTests
{
    [Fact]
    public async Task NewOrderAsync_ShouldSendTheCardToEveryStaffBrowser()
    {
        var hub = Substitute.For<IHubContext<AdminHub>>();
        var everyone = Substitute.For<IClientProxy>();
        hub.Clients.All.Returns(everyone);
        var card = new OrderCardViewModel { Id = Guid.NewGuid(), OrderNumber = "FO-1042" };

        await new AdminHubNotifier(hub).NewOrderAsync(card);

        await everyone.Received(1).SendCoreAsync(
            "NewOrder",
            Arg.Is<object?[]>(args => args.Length == 1 && ReferenceEquals(args[0], card)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderUpdatedAsync_ShouldSendTheIdStatusAndPaidFlagToEveryStaffBrowser()
    {
        var hub = Substitute.For<IHubContext<AdminHub>>();
        var everyone = Substitute.For<IClientProxy>();
        hub.Clients.All.Returns(everyone);
        Guid orderId = Guid.NewGuid();

        await new AdminHubNotifier(hub).OrderUpdatedAsync(orderId, OrderStatus.Cancelled, isPaid: true);

        await everyone.Received(1).SendCoreAsync(
            "OrderUpdated",
            Arg.Is<object?[]>(args => args.Length == 3
                && Equals(args[0], orderId)
                && Equals(args[1], OrderStatus.Cancelled)
                && Equals(args[2], true)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AddAdminSignalR_ShouldSendTheOrderCardAsJsonWithEnumsAsText()
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddAdminSignalR().BuildServiceProvider();
        IHubProtocol json = services.GetServices<IHubProtocol>().Single(p => p.Name == "json");
        var card = new OrderCardViewModel
        {
            Id = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
            OrderNumber = "FO-1042",
            DeliveryType = DeliveryType.Pickup,
            Status = OrderStatus.OutForDelivery,
            PaymentMethod = PaymentMethod.Cash,
            IsPaid = true,
            Items = [new OrderCardItemViewModel { Quantity = 2, Name = "Falafel Wrap", Extras = "Garlic sauce" }]
        };

        string payload = Encoding.UTF8.GetString(json.GetMessageBytes(
            new InvocationMessage(AdminHub.NewOrderEvent, [card])).Span);

        payload.ShouldContain("\"target\":\"NewOrder\"");
        payload.ShouldContain("\"orderNumber\":\"FO-1042\"");
        payload.ShouldContain("\"deliveryType\":\"Pickup\"");
        payload.ShouldContain("\"status\":\"OutForDelivery\"");
        payload.ShouldContain("\"isPaid\":true");
        payload.ShouldContain("\"paymentMethod\":\"Cash\"");
        payload.ShouldContain("\"items\":[{\"quantity\":2,\"name\":\"Falafel Wrap\",\"extras\":\"Garlic sauce\"}]");
    }

    [Fact]
    public async Task PendingCountChangedAsync_ShouldSendTheCountToEveryStaffBrowser()
    {
        var hub = Substitute.For<IHubContext<AdminHub>>();
        var everyone = Substitute.For<IClientProxy>();
        hub.Clients.All.Returns(everyone);

        await new AdminHubNotifier(hub).PendingCountChangedAsync(3);

        await everyone.Received(1).SendCoreAsync(
            "PendingCountChanged",
            Arg.Is<object?[]>(args => args.Length == 1 && Equals(args[0], 3)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AddAdminSignalR_ShouldRegisterTheHubNotifier()
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddAdminSignalR().BuildServiceProvider();

        services.GetRequiredService<IAdminNotifier>().ShouldBeOfType<AdminHubNotifier>();
    }
}

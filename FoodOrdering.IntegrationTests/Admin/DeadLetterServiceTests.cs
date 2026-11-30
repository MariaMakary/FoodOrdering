using Admin.Web.Messaging;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(RabbitMqCollection.Name)]
public class DeadLetterServiceTests(RabbitMqFixture rabbitMq)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly string Queue = QueueNames.AdminOrderPlaced;
    private static readonly string ErrorQueue = QueueNames.ErrorQueueFor(QueueNames.AdminOrderPlaced);

    [Fact]
    public async Task RequeueAsync_ShouldSendOnlyTheChosenMessageBackToItsQueueAndKeepTheOthers()
    {
        using IHost host = await StartHostAsync();
        await using IChannel channel = await OpenChannelAsync(host);
        await PurgeAsync(channel);
        List<OrderPlaced> failed = await DeadLetterAsync(host, channel, 3);

        bool requeued = await DeadLetters(host).RequeueAsync(Queue, failed[1].MessageId);

        requeued.ShouldBeTrue();
        BasicGetResult back = (await channel.BasicGetAsync(Queue, autoAck: true)).ShouldNotBeNull();
        back.BasicProperties.MessageId.ShouldBe(failed[1].MessageId.ToString());
        back.BasicProperties.Headers?.Keys.ShouldNotContain("x-death");
        (await channel.QueueDeclarePassiveAsync(Queue)).MessageCount.ShouldBe(0u);
        List<string?> stillWaiting = await DrainAsync(channel, ErrorQueue);
        stillWaiting.ShouldBe([failed[0].MessageId.ToString(), failed[2].MessageId.ToString()], ignoreOrder: true);

        await host.StopAsync();
    }

    [Fact]
    public async Task RequeueAsync_ShouldReturnFalseAndPutEveryMessageBack_WhenTheMessageIsNotInTheErrorQueue()
    {
        using IHost host = await StartHostAsync();
        await using IChannel channel = await OpenChannelAsync(host);
        await PurgeAsync(channel);
        await DeadLetterAsync(host, channel, 2);

        bool requeued = await DeadLetters(host).RequeueAsync(Queue, Guid.NewGuid());

        requeued.ShouldBeFalse();
        (await channel.QueueDeclarePassiveAsync(Queue)).MessageCount.ShouldBe(0u);
        (await channel.QueueDeclarePassiveAsync(ErrorQueue)).MessageCount.ShouldBe(2u);

        await host.StopAsync();
    }

    [Fact]
    public async Task CountWaitingAsync_ShouldReturnHowManyMessagesWaitInTheErrorQueue()
    {
        using IHost host = await StartHostAsync();
        await using IChannel channel = await OpenChannelAsync(host);
        await PurgeAsync(channel);
        await DeadLetterAsync(host, channel, 2);

        uint waiting = await DeadLetters(host).CountWaitingAsync(Queue);

        waiting.ShouldBe(2u);

        await host.StopAsync();
    }

    private async Task<IHost> StartHostAsync()
    {
        IHost host = rabbitMq.CreateHost(services => services.AddSingleton<IDeadLetterQueue, DeadLetterService>());
        await host.StartAsync();
        return host;
    }

    private static IDeadLetterQueue DeadLetters(IHost host) => host.Services.GetRequiredService<IDeadLetterQueue>();

    private static Task<IChannel> OpenChannelAsync(IHost host) =>
        host.Services.GetRequiredService<RabbitMqConnection>().CreateChannelAsync();

    private static async Task PurgeAsync(IChannel channel)
    {
        await channel.QueuePurgeAsync(Queue);
        await channel.QueuePurgeAsync(ErrorQueue);
    }

    private static async Task<List<OrderPlaced>> DeadLetterAsync(IHost host, IChannel channel, int count)
    {
        IMessagePublisher publisher = host.Services.GetRequiredService<IMessagePublisher>();
        var messages = new List<OrderPlaced>();
        for (int i = 0; i < count; i++)
        {
            OrderPlaced message = CreateOrderPlaced(i);
            await publisher.PublishAsync(message);
            BasicGetResult delivered = (await channel.BasicGetAsync(Queue, autoAck: false)).ShouldNotBeNull();
            await channel.BasicNackAsync(delivered.DeliveryTag, multiple: false, requeue: false);
            messages.Add(message);
        }

        DateTime deadline = DateTime.UtcNow + Timeout;
        while ((await channel.QueueDeclarePassiveAsync(ErrorQueue)).MessageCount < count)
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "The rejected messages never reached the error queue.");
            await Task.Delay(50);
        }

        return messages;
    }

    private static async Task<List<string?>> DrainAsync(IChannel channel, string queue)
    {
        var ids = new List<string?>();
        while (await channel.BasicGetAsync(queue, autoAck: true) is { } message)
        {
            ids.Add(message.BasicProperties.MessageId);
        }

        return ids;
    }

    private static OrderPlaced CreateOrderPlaced(int index)
    {
        Guid orderId = Guid.NewGuid();
        return new OrderPlaced
        {
            CorrelationId = orderId,
            OrderId = orderId,
            OrderNumber = $"FO-{9000 + index}",
            CustomerId = Guid.NewGuid(),
            CustomerName = "Sara Haddad",
            CustomerPhone = "+961 70 123 456",
            DeliveryType = DeliveryType.Pickup,
            PaymentMethod = PaymentMethod.Cash,
            Items = [new OrderItemDto { MenuItemId = Guid.NewGuid(), Name = "Fries", UnitPrice = 3.00m, Quantity = 1 }],
            Total = 3.00m,
            PlacedAt = DateTime.UtcNow
        };
    }
}

using System.Text;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RabbitMQ.Client;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Messaging;

[Collection(RabbitMqCollection.Name)]
public class RabbitMqDeadLetterTests(RabbitMqFixture rabbitMq)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly string OrderPlacedErrorQueue = QueueNames.ErrorQueueFor(QueueNames.AdminOrderPlaced);

    [Fact]
    public async Task StartAsync_ShouldDeclareTheDeadLetterExchangeAndEveryErrorQueue()
    {
        using IHost host = rabbitMq.CreateHost();
        await host.StartAsync();
        await using IChannel channel = await OpenChannelAsync(host);

        await channel.ExchangeDeclarePassiveAsync(RabbitMqOptions.DefaultDeadLetterExchangeName);
        foreach (QueueBinding binding in RabbitMqTopology.Bindings)
        {
            QueueDeclareOk errorQueue = await channel.QueueDeclarePassiveAsync(QueueNames.ErrorQueueFor(binding.Queue));
            errorQueue.QueueName.ShouldBe($"{binding.Queue}.error");
        }

        await host.StopAsync();
    }

    [Fact]
    public async Task BasicNackAsync_ShouldMoveTheMessageToItsErrorQueueWithAnXDeathHeader_WhenNotRequeued()
    {
        using IHost host = rabbitMq.CreateHost();
        await host.StartAsync();
        await using IChannel channel = await OpenChannelAsync(host);
        await PurgeAsync(channel);
        OrderPlaced message = CreateOrderPlaced();
        await host.Services.GetRequiredService<IMessagePublisher>().PublishAsync(message);

        BasicGetResult delivered = (await channel.BasicGetAsync(QueueNames.AdminOrderPlaced, autoAck: false)).ShouldNotBeNull();
        await channel.BasicNackAsync(delivered.DeliveryTag, multiple: false, requeue: false);

        BasicGetResult deadLettered = await WaitForMessageAsync(channel, OrderPlacedErrorQueue);
        deadLettered.BasicProperties.MessageId.ShouldBe(message.MessageId.ToString());
        IDictionary<string, object?> death = FirstDeath(deadLettered);
        Text(death["queue"]).ShouldBe(QueueNames.AdminOrderPlaced);
        Text(death["reason"]).ShouldBe("rejected");
        (await channel.QueueDeclarePassiveAsync(QueueNames.AdminOrderPlaced)).MessageCount.ShouldBe(0u);

        await host.StopAsync();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldEndInTheErrorQueue_WhenTheHandlerFailsEveryRetry()
    {
        var attempts = new AttemptCounter();
        using IHost host = rabbitMq.CreateHost(services =>
        {
            services.AddSingleton(attempts);
            services.AddSingleton(Substitute.For<IProcessedMessageStore>());
            services.AddSingleton(Substitute.For<IMessageLogWriter>());
            services.PostConfigure<RabbitMqOptions>(options => options.ConsumerRetryDelay = TimeSpan.Zero);
            services.AddHostedService<AlwaysFailingConsumer>();
        });
        await using (IChannel setup = await StartAndOpenChannelAsync(host))
        {
            await PurgeAsync(setup);
        }

        OrderPlaced message = CreateOrderPlaced();
        await host.Services.GetRequiredService<IMessagePublisher>().PublishAsync(message);

        await using IChannel channel = await OpenChannelAsync(host);
        BasicGetResult deadLettered = await WaitForMessageAsync(channel, OrderPlacedErrorQueue);
        deadLettered.BasicProperties.MessageId.ShouldBe(message.MessageId.ToString());
        Text(FirstDeath(deadLettered)["queue"]).ShouldBe(QueueNames.AdminOrderPlaced);
        attempts.Count.ShouldBe(new RabbitMqOptions().ConsumerRetryCount);

        await host.StopAsync();
    }

    private static async Task<IChannel> StartAndOpenChannelAsync(IHost host)
    {
        await host.StartAsync();
        return await OpenChannelAsync(host);
    }

    private static Task<IChannel> OpenChannelAsync(IHost host) =>
        host.Services.GetRequiredService<RabbitMqConnection>().CreateChannelAsync();

    private static async Task PurgeAsync(IChannel channel)
    {
        await channel.QueuePurgeAsync(QueueNames.AdminOrderPlaced);
        await channel.QueuePurgeAsync(OrderPlacedErrorQueue);
    }

    private static async Task<BasicGetResult> WaitForMessageAsync(IChannel channel, string queue)
    {
        DateTime deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            BasicGetResult? result = await channel.BasicGetAsync(queue, autoAck: true);
            if (result is not null)
            {
                return result;
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"No message arrived in {queue}.");
            }

            await Task.Delay(100);
        }
    }

    private static IDictionary<string, object?> FirstDeath(BasicGetResult result)
    {
        IDictionary<string, object?> headers = result.BasicProperties.Headers.ShouldNotBeNull();
        var deaths = headers["x-death"].ShouldBeAssignableTo<IList<object>>().ShouldNotBeNull();
        return deaths[0].ShouldBeAssignableTo<IDictionary<string, object?>>().ShouldNotBeNull();
    }

    private static string Text(object? value) => value switch
    {
        byte[] bytes => Encoding.UTF8.GetString(bytes),
        _ => value?.ToString() ?? string.Empty
    };

    private static OrderPlaced CreateOrderPlaced()
    {
        Guid orderId = Guid.NewGuid();
        return new OrderPlaced
        {
            CorrelationId = orderId,
            OrderId = orderId,
            OrderNumber = "FO-DLQ",
            CustomerId = Guid.NewGuid(),
            CustomerName = "Test Customer",
            CustomerPhone = "+961 70 000 000",
            DeliveryType = DeliveryType.Pickup,
            PaymentMethod = PaymentMethod.Cash,
            Items = [new OrderItemDto { MenuItemId = Guid.NewGuid(), Name = "Fries", UnitPrice = 3.00m, Quantity = 1 }],
            Total = 3.00m,
            PlacedAt = DateTime.UtcNow
        };
    }

    public sealed class AttemptCounter
    {
        private int _count;

        public int Count => _count;

        public void Increment() => Interlocked.Increment(ref _count);
    }

    public sealed class AlwaysFailingConsumer(RabbitMqConnection connection, IServiceScopeFactory scopeFactory, ILogger<AlwaysFailingConsumer> logger)
        : RabbitMqConsumerBase<OrderPlaced>(connection, scopeFactory, logger)
    {
        public override Task HandleAsync(OrderPlaced message, IServiceProvider services, CancellationToken ct)
        {
            services.GetRequiredService<AttemptCounter>().Increment();
            throw new InvalidOperationException("Simulated failure on every attempt.");
        }
    }
}

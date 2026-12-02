using RabbitMQ.Client;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;

namespace Shared.Messaging;

public sealed record QueueBinding(Type MessageType, string RoutingKey, string Queue);

public static class RabbitMqTopology
{
    public static IReadOnlyList<QueueBinding> Bindings { get; } =
    [
        new(typeof(OrderPlaced), RoutingKeys.OrderPlaced, QueueNames.AdminOrderPlaced),
        new(typeof(PaymentCompleted), RoutingKeys.PaymentCompleted, QueueNames.AdminPaymentCompleted),
        new(typeof(OrderCancelled), RoutingKeys.OrderCancelled, QueueNames.AdminOrderCancelled),
        new(typeof(DishRated), RoutingKeys.DishRated, QueueNames.AdminDishRated),
        new(typeof(OrderStatusChanged), RoutingKeys.OrderStatusChanged, QueueNames.ClientOrderStatusChanged),
        new(typeof(MenuItemUpdated), RoutingKeys.MenuItemUpdated, QueueNames.ClientMenuItemUpdated),
    ];

    public static string QueueFor(string messageTypeName) =>
        Bindings.FirstOrDefault(b => b.MessageType.Name == messageTypeName)?.Queue ?? string.Empty;

    public static string RoutingKeyFor(Type messageType) =>
        Bindings.FirstOrDefault(b => b.MessageType == messageType)?.RoutingKey
        ?? throw new ArgumentException($"No routing key is defined for {messageType.Name}.", nameof(messageType));

    public static Task DeclareAsync(IChannel channel, string exchangeName, CancellationToken ct = default) =>
        DeclareAsync(channel, exchangeName, RabbitMqOptions.DefaultDeadLetterExchangeName, ct);

    public static async Task DeclareAsync(IChannel channel, string exchangeName, string deadLetterExchangeName, CancellationToken ct = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: deadLetterExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        foreach (QueueBinding binding in Bindings)
        {
            string errorQueue = QueueNames.ErrorQueueFor(binding.Queue);
            await channel.QueueDeclareAsync(
                queue: errorQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: ct);

            await channel.QueueBindAsync(
                queue: errorQueue,
                exchange: deadLetterExchangeName,
                routingKey: binding.Queue,
                cancellationToken: ct);
        }

        await channel.ExchangeDeclareAsync(
            exchange: exchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        foreach (QueueBinding binding in Bindings)
        {
            await channel.QueueDeclareAsync(
                queue: binding.Queue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: QueueArguments(deadLetterExchangeName, binding.Queue),
                cancellationToken: ct);

            await channel.QueueBindAsync(
                queue: binding.Queue,
                exchange: exchangeName,
                routingKey: binding.RoutingKey,
                cancellationToken: ct);
        }
    }

    public static Dictionary<string, object?> QueueArguments(string deadLetterExchangeName, string queue) => new()
    {
        ["x-dead-letter-exchange"] = deadLetterExchangeName,
        ["x-dead-letter-routing-key"] = queue
    };
}

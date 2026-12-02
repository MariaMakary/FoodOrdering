using RabbitMQ.Client;
using Shared.Contracts.Messaging;
using Shared.Messaging;

namespace Admin.Web.Messaging;

public class DeadLetterService(RabbitMqConnection connection, ILogger<DeadLetterService> logger) : IDeadLetterQueue
{
    private static readonly CreateChannelOptions ConfirmedChannel =
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

    public IReadOnlyList<string> Queues { get; } =
    [
        QueueNames.AdminOrderPlaced,
        QueueNames.AdminPaymentCompleted,
        QueueNames.AdminOrderCancelled,
        QueueNames.AdminDishRated
    ];

    public async Task<uint> CountWaitingAsync(string queue, CancellationToken ct = default)
    {
        await using IChannel channel = await connection.CreateChannelAsync(ct);
        QueueDeclareOk errorQueue = await channel.QueueDeclarePassiveAsync(QueueNames.ErrorQueueFor(queue), ct);
        return errorQueue.MessageCount;
    }

    public async Task<bool> RequeueAsync(string queue, Guid messageId, CancellationToken ct = default)
    {
        string errorQueue = QueueNames.ErrorQueueFor(queue);
        string wanted = messageId.ToString();
        await using IChannel channel = await connection.CreateChannelAsync(ConfirmedChannel, ct);
        await channel.QueueDeclarePassiveAsync(queue, ct);
        uint waiting = (await channel.QueueDeclarePassiveAsync(errorQueue, ct)).MessageCount;

        var putBack = new List<ulong>();
        try
        {
            for (uint read = 0; read < waiting; read++)
            {
                BasicGetResult? message = await channel.BasicGetAsync(errorQueue, autoAck: false, ct);
                if (message is null)
                {
                    break;
                }

                if (message.BasicProperties.MessageId != wanted)
                {
                    putBack.Add(message.DeliveryTag);
                    continue;
                }

                await channel.BasicPublishAsync(
                    exchange: string.Empty,
                    routingKey: queue,
                    mandatory: true,
                    basicProperties: CopyProperties(message.BasicProperties),
                    body: message.Body,
                    cancellationToken: ct);
                await channel.BasicAckAsync(message.DeliveryTag, multiple: false, ct);

                logger.LogInformation("Requeued message {MessageId} from {ErrorQueue} to {Queue}", messageId, errorQueue, queue);
                return true;
            }

            logger.LogWarning("Message {MessageId} was not found in {ErrorQueue}, nothing was requeued", messageId, errorQueue);
            return false;
        }
        finally
        {
            foreach (ulong deliveryTag in putBack)
            {
                await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: true, CancellationToken.None);
            }
        }
    }

    private static BasicProperties CopyProperties(IReadOnlyBasicProperties original) => new()
    {
        MessageId = original.MessageId,
        Type = original.Type,
        ContentType = original.ContentType,
        CorrelationId = original.CorrelationId,
        Persistent = true,
        Headers = original.Headers?
            .Where(h => !h.Key.StartsWith("x-", StringComparison.Ordinal))
            .ToDictionary(h => h.Key, h => h.Value)
    };
}

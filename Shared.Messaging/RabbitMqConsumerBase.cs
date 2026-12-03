using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messages;
using Shared.Contracts.Serialization;

namespace Shared.Messaging;

public abstract class RabbitMqConsumerBase<TMessage>(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger logger) : BackgroundService where TMessage : MessageBase
{
    private const ushort PrefetchCount = 10;

    public static string QueueName { get; } = FindQueue();

    public abstract Task HandleAsync(TMessage message, IServiceProvider services, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IChannel channel = await connection.CreateChannelAsync(stoppingToken);
        try
        {
            await channel.BasicQosAsync(0, PrefetchCount, false, stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery, stoppingToken);
            await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken);

            logger.LogInformation("Consuming {MessageType} from {Queue}", typeof(TMessage).Name, QueueName);
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Stopped consuming {MessageType} from {Queue}", typeof(TMessage).Name, QueueName);
        }
        finally
        {
            await channel.DisposeAsync();
        }
    }

    internal async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        string messageType = typeof(TMessage).Name;
        string payload = Encoding.UTF8.GetString(delivery.Body.Span);
        Guid messageId = Guid.TryParse(delivery.BasicProperties.MessageId, out Guid propertyId) ? propertyId : Guid.Empty;
        try
        {
            TMessage message = JsonSerializer.Deserialize<TMessage>(payload, JsonOptions.Default)
                ?? throw new JsonException("The message body is empty.");
            messageId = message.MessageId;

            bool consumed = await HandleWithRetriesAsync(message, payload, stoppingToken);

            if (!consumed)
            {
                await WriteLogAsync(MessageLogEvent.DuplicateSkipped, messageId, payload, error: null);
            }

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
            if (consumed)
            {
                logger.LogInformation("Consumed {MessageType} {MessageId} from {Queue}", messageType, messageId, QueueName);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
        }
        catch (Exception exception)
        {
            string error = $"{exception.GetType().Name}: {exception.GetBaseException().Message}";
            logger.LogError(exception, "Failed {MessageType} {MessageId} from {Queue}: {Error}", messageType, messageId, QueueName, error);
            await WriteLogAsync(MessageLogEvent.ConsumeFailed, messageId, payload, error);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
        }
    }

    private async Task<bool> HandleWithRetriesAsync(TMessage message, string payload, CancellationToken stoppingToken)
    {
        int maxAttempts = Math.Max(1, connection.Settings.ConsumerRetryCount);
        int attempt = 1;
        while (true)
        {
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                return await HandleOnceAsync(message, payload, scope.ServiceProvider, stoppingToken);
            }
            catch (Exception exception) when (attempt < maxAttempts && exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Retry {Attempt}/{Max} for {MessageType} {MessageId}: {Error}",
                    attempt, maxAttempts, typeof(TMessage).Name, message.MessageId, $"{exception.GetType().Name}: {exception.GetBaseException().Message}");
                await Task.Delay(RetryDelayFor(attempt, connection.Settings.ConsumerRetryDelay), stoppingToken);
                attempt++;
            }
        }
    }

    public static TimeSpan RetryDelayFor(int attempt, TimeSpan firstDelay) =>
        firstDelay * Math.Pow(2, Math.Max(0, attempt - 1));

    private async Task<bool> HandleOnceAsync(TMessage message, string payload, IServiceProvider services, CancellationToken ct)
    {
        IProcessedMessageStore processedMessages = services.GetRequiredService<IProcessedMessageStore>();
        if (await processedMessages.IsProcessedAsync(message.MessageId, ct))
        {
            logger.LogInformation("Duplicate skipped: {MessageType} {MessageId} from {Queue} was already processed",
                typeof(TMessage).Name, message.MessageId, QueueName);
            return false;
        }

        IMessageLogWriter messageLog = services.GetRequiredService<IMessageLogWriter>();
        processedMessages.MarkProcessed(message.MessageId, typeof(TMessage).Name);
        messageLog.Add(MessageLogEvent.Consumed, message.MessageId, typeof(TMessage).Name, QueueName, payload);
        try
        {
            await HandleAsync(message, services, ct);
        }
        catch (Exception exception) when (processedMessages.IsDuplicate(exception))
        {
            logger.LogInformation("Duplicate skipped: {MessageType} {MessageId} from {Queue} was processed by another copy at the same time",
                typeof(TMessage).Name, message.MessageId, QueueName);
            return false;
        }

        if (messageLog.HasUnsavedEntries)
        {
            await WriteLogAsync(MessageLogEvent.Consumed, message.MessageId, payload, error: null);
        }

        return true;
    }

    private async Task WriteLogAsync(MessageLogEvent logEvent, Guid messageId, string payload, string? error)
    {
        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            IMessageLogWriter messageLog = scope.ServiceProvider.GetRequiredService<IMessageLogWriter>();
            messageLog.Add(logEvent, messageId, typeof(TMessage).Name, QueueName, payload, error);
            await messageLog.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not write the {LogEvent} MessageLog row for {MessageType} {MessageId}",
                logEvent, typeof(TMessage).Name, messageId);
        }
    }

    private static string FindQueue() =>
        RabbitMqTopology.Bindings.FirstOrDefault(b => b.MessageType == typeof(TMessage))?.Queue
        ?? throw new InvalidOperationException($"{typeof(TMessage).Name} has no queue in RabbitMqTopology.Bindings.");
}

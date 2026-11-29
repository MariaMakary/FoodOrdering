using System.Text;
using System.Text.Json;
using FoodOrdering.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;
using Shared.Contracts.Serialization;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.UnitTests.Messaging;

public sealed class RabbitMqConsumerBaseTests : IDisposable
{
    private const ulong DeliveryTag = 7;

    private readonly IProcessedMessageStore _store = Substitute.For<IProcessedMessageStore>();
    private readonly IMessageLogWriter _messageLog = Substitute.For<IMessageLogWriter>();
    private readonly IDishRatedHandler _handler = Substitute.For<IDishRatedHandler>();
    private readonly IChannel _channel = Substitute.For<IChannel>();
    private readonly ListLoggerProvider _logs = new();
    private readonly ServiceProvider _services;
    private readonly TestConsumer _consumer;

    public RabbitMqConsumerBaseTests()
    {
        _services = new ServiceCollection()
            .AddScoped(_ => _store)
            .AddScoped(_ => _messageLog)
            .AddSingleton(_handler)
            .AddLogging(logging => logging.AddProvider(_logs))
            .BuildServiceProvider();

        var connection = new RabbitMqConnection(
            Options.Create(new RabbitMqOptions()),
            Substitute.For<IHostEnvironment>(),
            NullLogger<RabbitMqConnection>.Instance);

        _consumer = new TestConsumer(
            connection,
            _services.GetRequiredService<IServiceScopeFactory>(),
            _services.GetRequiredService<ILogger<TestConsumer>>());
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldMarkThenHandleThenAck_WhenTheMessageIsNew()
    {
        DishRated message = NewMessage();

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = _store.IsProcessedAsync(message.MessageId, Arg.Any<CancellationToken>());
            _store.MarkProcessed(message.MessageId, nameof(DishRated));
            _messageLog.Add(MessageLogEvent.Consumed, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated, Arg.Any<string>(), null);
            _ = _handler.HandleAsync(Arg.Is<DishRated>(m => m.MessageId == message.MessageId), Arg.Any<CancellationToken>());
            _ = _channel.BasicAckAsync(DeliveryTag, false, Arg.Any<CancellationToken>());
        });
        await _channel.DidNotReceiveWithAnyArgs().BasicNackAsync(default, default, default, default);
        await _messageLog.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldSaveTheConsumedRowOnItsOwn_WhenTheHandlerIgnoresTheMessageWithoutSaving()
    {
        DishRated message = NewMessage();
        _messageLog.HasUnsavedEntries.Returns(true);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        _messageLog.Received(2).Add(MessageLogEvent.Consumed, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated, Arg.Any<string>(), null);
        await _messageLog.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _channel.Received(1).BasicAckAsync(DeliveryTag, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldLogTheConsumedMessageWithItsTypeAndMessageId()
    {
        DishRated message = NewMessage();

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        LogEntry entry = _logs.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Information);
        entry.Message.ShouldBe($"Consumed DishRated {message.MessageId} from {QueueNames.AdminDishRated}");
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldWriteTheWholeBodyAsThePayloadOfTheConsumedRow()
    {
        DishRated message = NewMessage();
        BasicDeliverEventArgs delivery = Delivery(message);
        string body = Encoding.UTF8.GetString(delivery.Body.Span);

        await _consumer.OnReceivedAsync(_channel, delivery, CancellationToken.None);

        _messageLog.Received(1).Add(MessageLogEvent.Consumed, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated, body, null);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldAckWithoutHandling_WhenTheMessageWasAlreadyProcessed()
    {
        DishRated message = NewMessage();
        _store.IsProcessedAsync(message.MessageId, Arg.Any<CancellationToken>()).Returns(true);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
        _store.DidNotReceiveWithAnyArgs().MarkProcessed(default, default!);
        await _channel.Received(1).BasicAckAsync(DeliveryTag, false, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicNackAsync(default, default, default, default);
        _logs.Entries.ShouldContain(e => e.Level == LogLevel.Information && e.Message.StartsWith("Duplicate skipped"));
        _messageLog.Received(1).Add(MessageLogEvent.DuplicateSkipped, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated, Arg.Any<string>(), null);
        _messageLog.DidNotReceive().Add(MessageLogEvent.Consumed, Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldAck_WhenTheSaveFailsBecauseAnotherCopyWasProcessedAtTheSameTime()
    {
        DishRated message = NewMessage();
        var duplicate = new InvalidOperationException("Simulated duplicate key.");
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).ThrowsAsync(duplicate);
        _store.IsDuplicate(duplicate).Returns(true);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _channel.Received(1).BasicAckAsync(DeliveryTag, false, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicNackAsync(default, default, default, default);
        _logs.Entries.ShouldContain(e => e.Level == LogLevel.Information && e.Message.StartsWith("Duplicate skipped"));
        _logs.Entries.ShouldNotContain(e => e.Level >= LogLevel.Warning);
        _messageLog.Received(1).Add(MessageLogEvent.DuplicateSkipped, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated, Arg.Any<string>(), null);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldNackWithoutRequeue_WhenTheHandlerFails()
    {
        DishRated message = NewMessage();
        var failure = new InvalidOperationException("Simulated handler failure.");
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).ThrowsAsync(failure);
        _store.IsDuplicate(failure).Returns(false);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicAckAsync(default, default, default);
        _logs.Entries.ShouldContain(e => e.Level == LogLevel.Error && e.Exception == failure);
        _logs.Entries.ShouldContain(e => e.Message == $"Failed DishRated {message.MessageId} from {QueueNames.AdminDishRated}: InvalidOperationException: Simulated handler failure.");
        _messageLog.Received(1).Add(MessageLogEvent.ConsumeFailed, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated,
            Arg.Any<string>(), "InvalidOperationException: Simulated handler failure.");
        await _messageLog.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldStillNack_WhenWritingTheFailedRowFails()
    {
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Simulated handler failure."));
        _messageLog.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Database is down."));

        await _consumer.OnReceivedAsync(_channel, Delivery(NewMessage()), CancellationToken.None);

        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
        _logs.Entries.ShouldContain(e => e.Level == LogLevel.Warning && e.Message.StartsWith("Could not write the ConsumeFailed MessageLog row"));
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldCheckTheMessageIdFromTheBody_WhenThePropertyIsMissing()
    {
        DishRated message = NewMessage();

        await _consumer.OnReceivedAsync(_channel, Delivery(message, propertyMessageId: null), CancellationToken.None);

        await _store.Received(1).IsProcessedAsync(message.MessageId, Arg.Any<CancellationToken>());
        _store.Received(1).MarkProcessed(message.MessageId, nameof(DishRated));
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldNackWithoutCheckingTheStore_WhenTheBodyIsNotValidJson()
    {
        BasicDeliverEventArgs delivery = Delivery(Encoding.UTF8.GetBytes("{ not json"), propertyMessageId: Guid.NewGuid().ToString());

        await _consumer.OnReceivedAsync(_channel, delivery, CancellationToken.None);

        await _store.DidNotReceiveWithAnyArgs().IsProcessedAsync(default, default);
        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
        _messageLog.Received(1).Add(MessageLogEvent.ConsumeFailed, Guid.Parse(delivery.BasicProperties.MessageId!), nameof(DishRated),
            QueueNames.AdminDishRated, "{ not json", Arg.Is<string>(error => error.StartsWith("JsonException")));
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldAckOnce_WhenTheHandlerFailsTwiceThenSucceeds()
    {
        DishRated message = NewMessage();
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromException(new InvalidOperationException("Order not received yet.")),
            Task.FromException(new InvalidOperationException("Order not received yet.")),
            Task.CompletedTask);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _handler.Received(3).HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>());
        await _channel.Received(1).BasicAckAsync(DeliveryTag, false, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicNackAsync(default, default, default, default);
        _logs.Entries.Where(e => e.Level == LogLevel.Warning).Select(e => e.Message).ShouldBe(
        [
            $"Retry 1/5 for DishRated {message.MessageId}: InvalidOperationException: Order not received yet.",
            $"Retry 2/5 for DishRated {message.MessageId}: InvalidOperationException: Order not received yet."
        ]);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldCheckForADuplicateAgainOnEveryAttempt()
    {
        DishRated message = NewMessage();
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromException(new InvalidOperationException("Order not received yet.")),
            Task.CompletedTask);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _store.Received(2).IsProcessedAsync(message.MessageId, Arg.Any<CancellationToken>());
        _store.Received(2).MarkProcessed(message.MessageId, nameof(DishRated));
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldNackWithoutRequeueAfterFiveAttempts_WhenTheHandlerAlwaysFails()
    {
        DishRated message = NewMessage();
        var failure = new InvalidOperationException("Simulated handler failure.");
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).ThrowsAsync(failure);

        await _consumer.OnReceivedAsync(_channel, Delivery(message), CancellationToken.None);

        await _handler.Received(5).HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>());
        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicAckAsync(default, default, default);
        _logs.Entries.Count(e => e.Level == LogLevel.Warning && e.Message.StartsWith("Retry ")).ShouldBe(4);
        _logs.Entries.ShouldContain(e => e.Level == LogLevel.Error && e.Exception == failure);
        _messageLog.Received(1).Add(MessageLogEvent.ConsumeFailed, message.MessageId, nameof(DishRated), QueueNames.AdminDishRated,
            Arg.Any<string>(), "InvalidOperationException: Simulated handler failure.");
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldNackBadJsonWithoutRetrying()
    {
        BasicDeliverEventArgs delivery = Delivery(Encoding.UTF8.GetBytes("{ not json"), propertyMessageId: Guid.NewGuid().ToString());

        await _consumer.OnReceivedAsync(_channel, delivery, CancellationToken.None);

        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
        _logs.Entries.ShouldNotContain(e => e.Message.StartsWith("Retry "));
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldUseTheConfiguredRetryCount()
    {
        var connection = new RabbitMqConnection(
            Options.Create(new RabbitMqOptions { ConsumerRetryCount = 2, ConsumerRetryDelay = TimeSpan.Zero }),
            Substitute.For<IHostEnvironment>(),
            NullLogger<RabbitMqConnection>.Instance);
        var consumer = new TestConsumer(connection, _services.GetRequiredService<IServiceScopeFactory>(), _services.GetRequiredService<ILogger<TestConsumer>>());
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Simulated handler failure."));

        await consumer.OnReceivedAsync(_channel, Delivery(NewMessage()), CancellationToken.None);

        await _handler.Received(2).HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>());
        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldRequeueWithoutMoreAttempts_WhenTheAppStopsDuringARetry()
    {
        using var stopping = new CancellationTokenSource();
        _handler.HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            stopping.Cancel();
            return Task.FromException(new InvalidOperationException("Order not received yet."));
        });

        await _consumer.OnReceivedAsync(_channel, Delivery(NewMessage()), stopping.Token);

        await _handler.Received(1).HandleAsync(Arg.Any<DishRated>(), Arg.Any<CancellationToken>());
        await _channel.Received(1).BasicNackAsync(DeliveryTag, false, true, Arg.Any<CancellationToken>());
        await _channel.DidNotReceiveWithAnyArgs().BasicAckAsync(default, default, default);
    }

    public void Dispose()
    {
        _services.Dispose();
        _logs.Dispose();
    }

    private static DishRated NewMessage() => new()
    {
        RatingId = Guid.NewGuid(),
        OrderId = Guid.NewGuid(),
        MenuItemId = Guid.NewGuid(),
        CustomerName = "Sara Haddad",
        Stars = 5,
        RatedAt = DateTime.UtcNow
    };

    private static BasicDeliverEventArgs Delivery(DishRated message) =>
        Delivery(message, message.MessageId.ToString());

    private static BasicDeliverEventArgs Delivery(DishRated message, string? propertyMessageId) =>
        Delivery(JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions.Default), propertyMessageId);

    private static BasicDeliverEventArgs Delivery(byte[] body, string? propertyMessageId) =>
        new(
            "test-consumer",
            DeliveryTag,
            redelivered: false,
            "food.events",
            RabbitMqTopology.RoutingKeyFor(typeof(DishRated)),
            new BasicProperties { MessageId = propertyMessageId, Type = nameof(DishRated) },
            body);

    public interface IDishRatedHandler
    {
        Task HandleAsync(DishRated message, CancellationToken ct);
    }

    public sealed class TestConsumer(RabbitMqConnection connection, IServiceScopeFactory scopeFactory, ILogger<TestConsumer> logger)
        : RabbitMqConsumerBase<DishRated>(connection, scopeFactory, logger)
    {
        public override Task HandleAsync(DishRated message, IServiceProvider services, CancellationToken ct) =>
            services.GetRequiredService<IDishRatedHandler>().HandleAsync(message, ct);
    }
}

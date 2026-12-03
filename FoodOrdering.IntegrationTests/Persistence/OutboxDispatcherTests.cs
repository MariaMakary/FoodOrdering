using Client.Web.Data;
using Client.Web.Messaging;
using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Shared.Contracts.Messaging;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shared.Contracts.Messages;
using Shared.Messaging;
using Shared.Persistence.Outbox;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public class OutboxDispatcherTests(PostgresFixture postgres)
{
    private readonly IMessagePublisher _publisher = Substitute.For<IMessagePublisher>();

    [Fact]
    public async Task DispatchPendingAsync_ShouldPublishTheRowAndSetSentAt()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled message = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, message);

        int sent = await NewDispatcher(connectionString).DispatchPendingAsync();

        sent.ShouldBe(1);
        await _publisher.Received(1).PublishAsync(Arg.Is<MessageBase>(m => m.MessageId == message.MessageId), Arg.Any<CancellationToken>());
        OutboxMessage row = await LoadAsync(connectionString, message.MessageId);
        row.SentAt.ShouldNotBeNull();
        row.Attempts.ShouldBe(0);
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldKeepSentAtNullAndCountTheAttempt_WhenPublishFails()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled message = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, message);
        _publisher.PublishAsync(Arg.Any<MessageBase>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("RabbitMQ is down"));

        int sent = await NewDispatcher(connectionString).DispatchPendingAsync();

        sent.ShouldBe(0);
        OutboxMessage row = await LoadAsync(connectionString, message.MessageId);
        row.SentAt.ShouldBeNull();
        row.Attempts.ShouldBe(1);
        row.LastError.ShouldBe("RabbitMQ is down");
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldSaveAPublishedOutRow_WhenTheRowIsSent()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled message = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, message);

        await NewDispatcher(connectionString).DispatchPendingAsync();

        MessageLog log = (await LoadLogsAsync(connectionString)).ShouldHaveSingleItem();
        log.MessageId.ShouldBe(message.MessageId);
        log.Type.ShouldBe(nameof(OrderCancelled));
        log.Direction.ShouldBe(MessageDirection.Out);
        log.Status.ShouldBe(MessageLogStatus.Published);
        log.Queue.ShouldBe(QueueNames.AdminOrderCancelled);
        log.Payload.ShouldContain(message.OrderId.ToString());
        log.Error.ShouldBeNull();
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldSaveAFailedOutRowWithTheError_WhenPublishFails()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled message = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, message);
        _publisher.PublishAsync(Arg.Any<MessageBase>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("RabbitMQ is down"));

        await NewDispatcher(connectionString).DispatchPendingAsync();

        MessageLog log = (await LoadLogsAsync(connectionString)).ShouldHaveSingleItem();
        log.MessageId.ShouldBe(message.MessageId);
        log.Direction.ShouldBe(MessageDirection.Out);
        log.Status.ShouldBe(MessageLogStatus.Failed);
        log.Error.ShouldBe("RabbitMQ is down");
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldStopAtTheFirstFailure_WhenPublishFailsSoLaterRowsKeepTheirOrder()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled first = NewMessage(DateTime.UtcNow.AddSeconds(-10));
        OrderCancelled second = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, second, first);
        _publisher.PublishAsync(Arg.Is<MessageBase>(m => m.MessageId == first.MessageId), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("RabbitMQ is down"));

        await NewDispatcher(connectionString).DispatchPendingAsync();

        await _publisher.DidNotReceive().PublishAsync(Arg.Is<MessageBase>(m => m.MessageId == second.MessageId), Arg.Any<CancellationToken>());
        (await LoadAsync(connectionString, second.MessageId)).SentAt.ShouldBeNull();
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldSetTheRowAsideAndSendTheNextOnes_WhenARowCannotBeRead()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled broken = NewMessage(DateTime.UtcNow.AddSeconds(-10));
        OrderCancelled next = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, broken, next);
        await using (ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString))
        {
            OutboxMessage row = await context.Set<OutboxMessage>().SingleAsync(m => m.Id == broken.MessageId);
            row.Type = "RetiredMessage";
            await context.SaveChangesAsync();
        }
        OutboxDispatcher<ClientDbContext> dispatcher = NewDispatcher(connectionString);

        int sent = await dispatcher.DispatchPendingAsync();
        int sentAgain = await dispatcher.DispatchPendingAsync();

        sent.ShouldBe(1);
        sentAgain.ShouldBe(0);
        await _publisher.Received(1).PublishAsync(Arg.Is<MessageBase>(m => m.MessageId == next.MessageId), Arg.Any<CancellationToken>());
        OutboxMessage setAside = await LoadAsync(connectionString, broken.MessageId);
        setAside.SentAt.ShouldBeNull();
        setAside.FailedAt.ShouldNotBeNull();
        setAside.LastError!.ShouldContain("RetiredMessage");
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldPublishTheOldestRowFirst()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        OrderCancelled older = NewMessage(DateTime.UtcNow.AddSeconds(-10));
        OrderCancelled newer = NewMessage(DateTime.UtcNow);
        await SaveAsync(connectionString, newer, older);
        var published = new List<Guid>();
        _publisher.PublishAsync(Arg.Do<MessageBase>(m => published.Add(m.MessageId)), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        await NewDispatcher(connectionString).DispatchPendingAsync();

        published.ShouldBe([older.MessageId, newer.MessageId]);
    }

    [Fact]
    public async Task DispatchPendingAsync_ShouldSkipRowsThatWereAlreadySent()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<ClientDbContext>();
        await SaveAsync(connectionString, NewMessage(DateTime.UtcNow));
        OutboxDispatcher<ClientDbContext> dispatcher = NewDispatcher(connectionString);
        await dispatcher.DispatchPendingAsync();

        int sentAgain = await dispatcher.DispatchPendingAsync();

        sentAgain.ShouldBe(0);
        await _publisher.Received(1).PublishAsync(Arg.Any<MessageBase>(), Arg.Any<CancellationToken>());
    }

    private OutboxDispatcher<ClientDbContext> NewDispatcher(string connectionString)
    {
        ServiceProvider services = new ServiceCollection()
            .AddDbContext<ClientDbContext>(options => options.UseNpgsql(connectionString))
            .AddScoped<IMessageLogWriter, MessageLogWriter>()
            .AddSingleton(_publisher)
            .BuildServiceProvider();

        return new OutboxDispatcher<ClientDbContext>(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new OutboxOptions()),
            NullLogger<OutboxDispatcher<ClientDbContext>>.Instance);
    }

    private async Task SaveAsync(string connectionString, params OrderCancelled[] messages)
    {
        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        var outbox = new EfOutbox<ClientDbContext>(context);
        foreach (OrderCancelled message in messages)
        {
            outbox.Add(message);
        }
        await context.SaveChangesAsync();
    }

    private async Task<List<MessageLog>> LoadLogsAsync(string connectionString)
    {
        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        return await context.MessageLogs.ToListAsync();
    }

    private async Task<OutboxMessage> LoadAsync(string connectionString, Guid messageId)
    {
        await using ClientDbContext context = postgres.NewDbContext<ClientDbContext>(connectionString);
        return await context.Set<OutboxMessage>().SingleAsync(m => m.Id == messageId);
    }

    private static OrderCancelled NewMessage(DateTime createdAt)
    {
        Guid orderId = Guid.NewGuid();
        return new OrderCancelled
        {
            OrderId = orderId,
            CorrelationId = orderId,
            Reason = "Changed my mind",
            CancelledAt = createdAt,
            CreatedAt = createdAt
        };
    }
}

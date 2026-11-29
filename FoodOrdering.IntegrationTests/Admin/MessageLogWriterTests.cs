using Admin.Web.Data;
using Admin.Web.Messaging.Consumers;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Enums;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using RabbitMQ.Client;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class MessageLogWriterTests(PostgresFixture postgres)
{
    [Fact]
    public async Task OnReceivedAsync_ShouldSaveAProcessedInRow_WhenTheMessageIsConsumed()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        PaymentCompleted message = Message(await SeedOrderAsync(connectionString));

        await ReceiveAsync(connectionString, message);

        MessageLog row = (await LoadLogsAsync(connectionString)).ShouldHaveSingleItem();
        row.MessageId.ShouldBe(message.MessageId);
        row.Type.ShouldBe(nameof(PaymentCompleted));
        row.Direction.ShouldBe(MessageDirection.In);
        row.Status.ShouldBe(MessageLogStatus.Processed);
        row.Queue.ShouldBe(QueueNames.AdminPaymentCompleted);
        row.Payload.ShouldContain(message.PaymentId.ToString());
        row.Error.ShouldBeNull();
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldStillSaveAProcessedLogRow_WhenTheHandlerIgnoresTheMessageWithoutSaving()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid orderId = await SeedOrderAsync(connectionString);
        PaymentCompleted first = Message(orderId);
        await ReceiveAsync(connectionString, first);

        PaymentCompleted sameMessageAgainWithNewId = first with { MessageId = Guid.NewGuid() };
        await ReceiveAsync(connectionString, sameMessageAgainWithNewId);

        List<MessageLog> rows = await LoadLogsAsync(connectionString);
        rows.Count.ShouldBe(2);
        rows.ShouldAllBe(r => r.Status == MessageLogStatus.Processed);
        rows.Select(r => r.MessageId).ShouldBe([first.MessageId, sameMessageAgainWithNewId.MessageId], ignoreOrder: true);
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await context.ProcessedMessages.SingleAsync()).MessageId.ShouldBe(first.MessageId);
        (await context.Payments.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldSaveOnlyAFailedRow_WhenTheHandlerFails()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        PaymentCompleted message = Message(Guid.NewGuid());

        await ReceiveAsync(connectionString, message);

        MessageLog row = (await LoadLogsAsync(connectionString)).ShouldHaveSingleItem();
        row.MessageId.ShouldBe(message.MessageId);
        row.Direction.ShouldBe(MessageDirection.In);
        row.Status.ShouldBe(MessageLogStatus.Failed);
        row.Error.ShouldNotBeNullOrWhiteSpace();
        row.Payload.ShouldContain(message.OrderId.ToString());
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await context.ProcessedMessages.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task OnReceivedAsync_ShouldSaveADuplicateSkippedRow_WhenTheSameMessageArrivesTwice()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        PaymentCompleted message = Message(await SeedOrderAsync(connectionString));

        await ReceiveAsync(connectionString, message);
        await ReceiveAsync(connectionString, message);

        List<MessageLog> rows = await LoadLogsAsync(connectionString);
        rows.Select(r => r.Status).ShouldBe([MessageLogStatus.Processed, MessageLogStatus.DuplicateSkipped]);
        rows.ShouldAllBe(r => r.MessageId == message.MessageId && r.Direction == MessageDirection.In);
    }

    private static async Task ReceiveAsync(string connectionString, PaymentCompleted message)
    {
        using IHost host = AdminConsumerHost.Build(connectionString);
        await AdminConsumerHost.ConsumerOf<PaymentCompletedConsumer>(host)
            .OnReceivedAsync(Substitute.For<IChannel>(), ConsumerDeliveries.Create(message, 1), CancellationToken.None);
    }

    private async Task<List<MessageLog>> LoadLogsAsync(string connectionString)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return await context.MessageLogs.OrderBy(m => m.CreatedAt).ToListAsync();
    }

    private async Task<Guid> SeedOrderAsync(string connectionString)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return (await AdminOrderSeed.AddOrderAsync(context)).Id;
    }

    private static PaymentCompleted Message(Guid orderId) => new()
    {
        CorrelationId = orderId,
        OrderId = orderId,
        PaymentId = Guid.NewGuid(),
        Amount = 27.00m,
        Method = PaymentMethod.Online,
        PaidAt = AdminOrderSeed.PlacedAt.AddSeconds(18)
    };
}

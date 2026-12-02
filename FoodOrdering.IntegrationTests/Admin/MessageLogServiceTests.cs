using Admin.Web.Data;
using Admin.Web.Messaging;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Enums;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shared.Contracts.Messaging;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class MessageLogServiceTests(PostgresFixture postgres)
{
    private static readonly DateTime Start = new(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);
    private readonly IDeadLetterQueue _deadLetters = NewDeadLetterQueue();

    private static IDeadLetterQueue NewDeadLetterQueue()
    {
        IDeadLetterQueue deadLetters = Substitute.For<IDeadLetterQueue>();
        deadLetters.Queues.Returns([QueueNames.AdminOrderPlaced, QueueNames.AdminPaymentCompleted]);
        return deadLetters;
    }

    [Fact]
    public async Task GetLogAsync_ShouldFilterByTypeDirectionAndStatusNewestFirst()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await SeedAsync(connectionString,
            Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Processed, 1),
            Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Processed, 3),
            Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 2),
            Row("OrderStatusChanged", MessageDirection.Out, MessageLogStatus.Published, 4));

        MessageLogViewModel log = await InServiceAsync(connectionString,
            s => s.GetLogAsync("OrderPlaced", MessageDirection.In, MessageLogStatus.Processed, page: 1));

        log.TotalCount.ShouldBe(2);
        log.Rows.Select(r => r.CreatedAt).ShouldBe([Start.AddMinutes(3), Start.AddMinutes(1)]);
        log.Types.ShouldContain("OrderPlaced");
    }

    [Fact]
    public async Task GetLogAsync_ShouldIgnoreAnUnknownType()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await SeedAsync(connectionString, Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Processed, 1));

        MessageLogViewModel log = await InServiceAsync(connectionString, s => s.GetLogAsync("Nonsense", null, null, page: 1));

        log.Type.ShouldBeNull();
        log.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetLogAsync_ShouldCountTheDeadLettersForTheTab_WhenAFilterHidesThem()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog first = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        await SeedAsync(connectionString,
            first,
            Row("OrderPlaced", MessageDirection.Out, MessageLogStatus.Requeued, 2, messageId: first.MessageId),
            Row("PaymentCompleted", MessageDirection.In, MessageLogStatus.Failed, 3, QueueNames.AdminPaymentCompleted),
            Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 4),
            Row("OrderStatusChanged", MessageDirection.Out, MessageLogStatus.Published, 5));

        MessageLogViewModel log = await InServiceAsync(connectionString,
            s => s.GetLogAsync("OrderStatusChanged", null, null, page: 1));

        log.TotalCount.ShouldBe(1);
        log.DeadLetterCount.ShouldBe(2);
    }

    [Fact]
    public async Task GetDeadLettersAsync_ShouldListFailedAdminMessagesAndTheWaitingCounts()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog failed = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        await SeedAsync(connectionString,
            failed,
            Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Processed, 2),
            Row("OrderStatusChanged", MessageDirection.Out, MessageLogStatus.Failed, 3),
            Row("OrderStatusChanged", MessageDirection.In, MessageLogStatus.Failed, 4, QueueNames.ClientOrderStatusChanged));
        _deadLetters.CountWaitingAsync(QueueNames.AdminOrderPlaced, Arg.Any<CancellationToken>()).Returns(1u);

        DeadLetterViewModel page = await InServiceAsync(connectionString, s => s.GetDeadLettersAsync(page: 1));

        page.BrokerAvailable.ShouldBeTrue();
        page.Rows.ShouldHaveSingleItem().LogId.ShouldBe(failed.Id);
        page.Queues.Single(q => q.OriginalQueue == QueueNames.AdminOrderPlaced).Waiting.ShouldBe(1u);
        page.Queues.Single(q => q.OriginalQueue == QueueNames.AdminOrderPlaced).ErrorQueue.ShouldBe("admin.order-placed.error");
    }

    [Fact]
    public async Task GetDeadLettersAsync_ShouldStillListTheRows_WhenRabbitMqIsDown()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await SeedAsync(connectionString, Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1));
        _deadLetters.CountWaitingAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("down"));

        DeadLetterViewModel page = await InServiceAsync(connectionString, s => s.GetDeadLettersAsync(page: 1));

        page.BrokerAvailable.ShouldBeFalse();
        page.Queues.ShouldAllBe(q => q.Waiting == null);
        page.Rows.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RequeueAsync_ShouldLogRequeuedAndDropTheMessageFromDeadLetters()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog failed = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        await SeedAsync(connectionString, failed);
        _deadLetters.RequeueAsync(QueueNames.AdminOrderPlaced, failed.MessageId, Arg.Any<CancellationToken>()).Returns(true);

        ServiceResult result = await InServiceAsync(connectionString, s => s.RequeueAsync(failed.Id));

        result.Succeeded.ShouldBeTrue();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        MessageLog requeued = await check.MessageLogs.SingleAsync(m => m.Status == MessageLogStatus.Requeued);
        requeued.MessageId.ShouldBe(failed.MessageId);
        requeued.Queue.ShouldBe(QueueNames.AdminOrderPlaced);
        requeued.Payload.ShouldBe(failed.Payload);
        (await InServiceAsync(connectionString, s => s.GetDeadLettersAsync(page: 1))).Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetDeadLettersAsync_ShouldShowTheMessageAgain_WhenItFailsAgainAfterARequeue()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog first = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        MessageLog requeued = Row("OrderPlaced", MessageDirection.Out, MessageLogStatus.Requeued, 2, messageId: first.MessageId);
        MessageLog again = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 3, messageId: first.MessageId);
        await SeedAsync(connectionString, first, requeued, again);

        DeadLetterViewModel page = await InServiceAsync(connectionString, s => s.GetDeadLettersAsync(page: 1));

        page.Rows.ShouldHaveSingleItem().LogId.ShouldBe(again.Id);
    }

    [Fact]
    public async Task RequeueAsync_ShouldSayItIsGone_WhenTheMessageIsNoLongerInTheErrorQueue()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog failed = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        await SeedAsync(connectionString, failed);
        _deadLetters.RequeueAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);

        ServiceResult result = await InServiceAsync(connectionString, s => s.RequeueAsync(failed.Id));

        result.Error.ShouldBe(MessageErrors.NotInErrorQueue);
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        (await check.MessageLogs.AnyAsync(m => m.Status == MessageLogStatus.Requeued)).ShouldBeFalse();
    }

    [Fact]
    public async Task RequeueAsync_ShouldReturnAClearError_WhenRabbitMqIsDown()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog failed = Row("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 1);
        await SeedAsync(connectionString, failed);
        _deadLetters.RequeueAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("down"));

        ServiceResult result = await InServiceAsync(connectionString, s => s.RequeueAsync(failed.Id));

        result.Error.ShouldBe(MessageErrors.BrokerUnavailable);
    }

    [Theory]
    [InlineData(MessageLogStatus.Processed)]
    [InlineData(MessageLogStatus.Published)]
    public async Task RequeueAsync_ShouldRefuse_WhenTheRowIsNotAFailedIncomingMessage(MessageLogStatus status)
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        MessageLog row = Row("OrderPlaced", MessageDirection.In, status, 1);
        await SeedAsync(connectionString, row);

        ServiceResult result = await InServiceAsync(connectionString, s => s.RequeueAsync(row.Id));

        result.Error.ShouldBe(MessageErrors.NotADeadLetter);
        await _deadLetters.DidNotReceiveWithAnyArgs().RequeueAsync(default!, default, default);
    }

    [Fact]
    public async Task RequeueAsync_ShouldReturnNotFound_WhenTheRowDoesNotExist()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();

        ServiceResult result = await InServiceAsync(connectionString, s => s.RequeueAsync(Guid.NewGuid()));

        result.Error.ShouldBe(MessageErrors.NotFound);
    }

    private async Task<T> InServiceAsync<T>(string connectionString, Func<MessageLogService, Task<T>> action)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return await action(new MessageLogService(new MessageLogRepository(context), _deadLetters, NullLogger<MessageLogService>.Instance));
    }

    private async Task SeedAsync(string connectionString, params MessageLog[] rows)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        context.MessageLogs.AddRange(rows);
        await context.SaveChangesAsync();
    }

    private static MessageLog Row(
        string type,
        MessageDirection direction,
        MessageLogStatus status,
        int minutes,
        string queue = QueueNames.AdminOrderPlaced,
        Guid? messageId = null) => new()
    {
        Id = Guid.NewGuid(),
        MessageId = messageId ?? Guid.NewGuid(),
        Type = type,
        Direction = direction,
        Status = status,
        Queue = queue,
        Error = status == MessageLogStatus.Failed ? "InvalidOperationException: boom" : null,
        Payload = "{\"orderNumber\":\"FO-1042\"}",
        CreatedAt = Start.AddMinutes(minutes)
    };
}

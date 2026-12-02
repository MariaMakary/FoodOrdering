using Admin.Web.Messaging;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Enums;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Shared.Contracts.Messaging;
using Shared.Messaging;

namespace Admin.Web.Services;

public class MessageLogService(
    IMessageLogRepository log,
    IDeadLetterQueue deadLetters,
    ILogger<MessageLogService> logger) : IMessageLogService
{
    private static readonly IReadOnlyList<string> MessageTypes =
        RabbitMqTopology.Bindings.Select(b => b.MessageType.Name).Order().ToList();

    public async Task<MessageLogViewModel> GetLogAsync(
        string? type,
        MessageDirection? direction,
        MessageLogStatus? status,
        int page,
        CancellationToken ct = default)
    {
        string? knownType = type is not null && MessageTypes.Contains(type) ? type : null;
        int totalCount = await log.CountAsync(knownType, direction, status, ct);
        (int currentPage, int totalPages) = Paging(page, totalCount, MessageLogViewModel.PageSize);
        List<MessageLog> rows = totalCount == 0
            ? []
            : await log.GetPageAsync(knownType, direction, status, (currentPage - 1) * MessageLogViewModel.PageSize, MessageLogViewModel.PageSize, ct);
        int deadLetterCount = await log.CountDeadLettersAsync(deadLetters.Queues, ct);

        return new MessageLogViewModel
        {
            Type = knownType,
            Direction = direction,
            Status = status,
            Page = currentPage,
            TotalPages = totalPages,
            TotalCount = totalCount,
            DeadLetterCount = deadLetterCount,
            Types = MessageTypes,
            Rows = rows.Select(ToRow).ToList()
        };
    }

    public async Task<DeadLetterViewModel> GetDeadLettersAsync(int page, CancellationToken ct = default)
    {
        (IReadOnlyList<ErrorQueueViewModel> queues, bool brokerAvailable) = await CountWaitingAsync(ct);
        int totalCount = await log.CountDeadLettersAsync(deadLetters.Queues, ct);
        (int currentPage, int totalPages) = Paging(page, totalCount, DeadLetterViewModel.PageSize);
        List<MessageLog> rows = totalCount == 0
            ? []
            : await log.GetDeadLetterPageAsync(deadLetters.Queues, (currentPage - 1) * DeadLetterViewModel.PageSize, DeadLetterViewModel.PageSize, ct);

        return new DeadLetterViewModel
        {
            BrokerAvailable = brokerAvailable,
            Queues = queues,
            Page = currentPage,
            TotalPages = totalPages,
            TotalCount = totalCount,
            Rows = rows.Select(r => new DeadLetterRowViewModel
            {
                LogId = r.Id,
                MessageId = r.MessageId,
                Type = r.Type,
                OriginalQueue = r.Queue,
                Error = r.Error,
                FailedAt = r.CreatedAt
            }).ToList()
        };
    }

    public async Task<ServiceResult> RequeueAsync(Guid logId, CancellationToken ct = default)
    {
        MessageLog? failed = await log.GetByIdAsync(logId, ct);
        if (failed is null)
        {
            return ServiceResult.Failure(MessageErrors.NotFound);
        }

        if (failed.Direction != MessageDirection.In
            || failed.Status != MessageLogStatus.Failed
            || !deadLetters.Queues.Contains(failed.Queue))
        {
            return ServiceResult.Failure(MessageErrors.NotADeadLetter);
        }

        DateTime requeuedAt = DateTime.UtcNow;
        bool found;
        try
        {
            found = await deadLetters.RequeueAsync(failed.Queue, failed.MessageId, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Could not requeue message {MessageId} from {ErrorQueue}",
                failed.MessageId, QueueNames.ErrorQueueFor(failed.Queue));
            return ServiceResult.Failure(MessageErrors.BrokerUnavailable);
        }

        if (!found)
        {
            return ServiceResult.Failure(MessageErrors.NotInErrorQueue);
        }

        log.Add(new MessageLog
        {
            Id = Guid.NewGuid(),
            MessageId = failed.MessageId,
            Type = failed.Type,
            Direction = MessageDirection.Out,
            Status = MessageLogStatus.Requeued,
            Queue = failed.Queue,
            Payload = failed.Payload,
            CreatedAt = requeuedAt
        });
        await log.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    private async Task<(IReadOnlyList<ErrorQueueViewModel> Queues, bool BrokerAvailable)> CountWaitingAsync(CancellationToken ct)
    {
        var queues = new List<ErrorQueueViewModel>();
        bool available = true;
        foreach (string queue in deadLetters.Queues)
        {
            uint? waiting = null;
            if (available)
            {
                try
                {
                    waiting = await deadLetters.CountWaitingAsync(queue, ct);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(exception, "Could not read how many messages wait in {ErrorQueue}", QueueNames.ErrorQueueFor(queue));
                    available = false;
                }
            }

            queues.Add(new ErrorQueueViewModel(queue, QueueNames.ErrorQueueFor(queue), waiting));
        }

        return (queues, available);
    }

    private static (int Page, int TotalPages) Paging(int page, int totalCount, int pageSize)
    {
        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return (Math.Clamp(page, 1, Math.Max(totalPages, 1)), totalPages);
    }

    private static MessageLogRowViewModel ToRow(MessageLog row) => new()
    {
        Id = row.Id,
        MessageId = row.MessageId,
        Type = row.Type,
        Direction = row.Direction,
        Status = row.Status,
        Queue = row.Queue,
        Error = row.Error,
        Payload = row.Payload,
        CreatedAt = row.CreatedAt
    };
}

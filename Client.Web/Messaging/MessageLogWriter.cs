using Client.Web.Data;
using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Shared.Messaging;

namespace Client.Web.Messaging;

public class MessageLogWriter(ClientDbContext context) : IMessageLogWriter
{
    public bool HasUnsavedEntries =>
        context.ChangeTracker.Entries<MessageLog>().Any(entry => entry.State == EntityState.Added);

    public void Add(MessageLogEvent logEvent, Guid messageId, string messageType, string queue, string payload, string? error = null)
    {
        (MessageDirection direction, MessageLogStatus status) = logEvent switch
        {
            MessageLogEvent.Published => (MessageDirection.Out, MessageLogStatus.Published),
            MessageLogEvent.PublishFailed => (MessageDirection.Out, MessageLogStatus.Failed),
            MessageLogEvent.Consumed => (MessageDirection.In, MessageLogStatus.Processed),
            MessageLogEvent.ConsumeFailed => (MessageDirection.In, MessageLogStatus.Failed),
            MessageLogEvent.DuplicateSkipped => (MessageDirection.In, MessageLogStatus.DuplicateSkipped),
            _ => throw new ArgumentOutOfRangeException(nameof(logEvent), logEvent, null)
        };

        context.MessageLogs.Add(new MessageLog
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            Type = messageType,
            Direction = direction,
            Status = status,
            Queue = queue,
            Error = error,
            Payload = payload,
            CreatedAt = DateTime.UtcNow
        });
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);
}

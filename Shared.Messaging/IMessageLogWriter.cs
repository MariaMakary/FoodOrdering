namespace Shared.Messaging;

public enum MessageLogEvent
{
    Published,
    PublishFailed,
    Consumed,
    ConsumeFailed,
    DuplicateSkipped
}

public interface IMessageLogWriter
{
    bool HasUnsavedEntries { get; }

    void Add(MessageLogEvent logEvent, Guid messageId, string messageType, string queue, string payload, string? error = null);

    Task SaveChangesAsync(CancellationToken ct = default);
}

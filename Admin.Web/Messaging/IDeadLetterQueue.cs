namespace Admin.Web.Messaging;

public interface IDeadLetterQueue
{
    IReadOnlyList<string> Queues { get; }
    Task<uint> CountWaitingAsync(string queue, CancellationToken ct = default);
    Task<bool> RequeueAsync(string queue, Guid messageId, CancellationToken ct = default);
}

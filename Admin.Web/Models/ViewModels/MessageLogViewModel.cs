using Admin.Web.Models.Enums;

namespace Admin.Web.Models.ViewModels;

public class MessageLogViewModel
{
    public const int PageSize = 20;

    public string? Type { get; init; }
    public MessageDirection? Direction { get; init; }
    public MessageLogStatus? Status { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public int DeadLetterCount { get; init; }
    public IReadOnlyList<string> Types { get; init; } = [];
    public IReadOnlyList<MessageLogRowViewModel> Rows { get; init; } = [];
}

public class MessageLogRowViewModel
{
    public Guid Id { get; init; }
    public Guid MessageId { get; init; }
    public string Type { get; init; } = string.Empty;
    public MessageDirection Direction { get; init; }
    public MessageLogStatus Status { get; init; }
    public string Queue { get; init; } = string.Empty;
    public string? Error { get; init; }
    public string Payload { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}

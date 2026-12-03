using Admin.Web.Models.Enums;

namespace Admin.Web.Models.ViewModels;

public class MessageLogViewModel
{
    public string? Type { get; init; }
    public MessageDirection? Direction { get; init; }
    public MessageLogStatus? Status { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public int DeadLetterCount { get; init; }
    public IReadOnlyList<string> Types { get; init; } = [];
    public IReadOnlyList<MessageLogRowViewModel> Rows { get; init; } = [];

    public PagerViewModel Pager => new(Page, TotalPages, "Index", page =>
    {
        var route = new Dictionary<string, string>();
        if (Type is not null)
        {
            route["type"] = Type;
        }

        if (Direction is not null)
        {
            route["direction"] = Direction.Value.ToString();
        }

        if (Status is not null)
        {
            route["status"] = Status.Value.ToString();
        }

        return PagerViewModel.WithPage(route, page);
    });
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

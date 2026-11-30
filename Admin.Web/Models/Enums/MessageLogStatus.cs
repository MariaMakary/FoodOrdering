namespace Admin.Web.Models.Enums;

public enum MessageLogStatus
{
    Received = 0,
    Processed = 1,
    Published = 2,
    Failed = 3,
    DuplicateSkipped = 4,
    Requeued = 5
}

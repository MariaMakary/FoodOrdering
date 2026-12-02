using System.Globalization;
using Admin.Web.Models.Enums;
using Shared.Contracts.Formatting;

namespace Admin.Web.Services;

public static class MessageLogTexts
{
    public const int ShortIdLength = 8;
    public const string NoDeadLettersText = "No failed messages. Every message was processed.";
    public const string RequeueConfirmText = "Send this message back to its queue to be processed again?";

    public static string ShortIdOf(Guid messageId) => messageId.ToString()[..ShortIdLength];

    public static string ArrowOf(MessageDirection direction) => direction == MessageDirection.Out ? "→" : "←";

    public static string DirectionTitleOf(MessageDirection direction) =>
        direction == MessageDirection.Out ? "Out" : "In";

    public static string DirectionHintOf(MessageDirection direction) =>
        direction == MessageDirection.Out ? "Sent by the Admin app" : "Received by the Admin app";

    public static string StatusTitleOf(MessageLogStatus status) => status switch
    {
        MessageLogStatus.DuplicateSkipped => "Duplicate skipped",
        _ => status.ToString()
    };

    public static string TimeOf(DateTime utc, RestaurantTime clock) =>
        clock.ToLocal(utc).ToString("d MMM · HH:mm:ss", CultureInfo.InvariantCulture);
}

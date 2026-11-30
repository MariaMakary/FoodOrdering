namespace Admin.Web.Services;

public static class MessageErrors
{
    public static readonly ServiceError NotFound =
        new(nameof(NotFound), "This log row doesn't exist.");

    public static readonly ServiceError NotADeadLetter =
        new(nameof(NotADeadLetter), "Only a message the Admin app failed to process can be requeued.");

    public static readonly ServiceError NotInErrorQueue =
        new(nameof(NotInErrorQueue), "This message is no longer in its error queue. It may have been requeued already.");

    public static readonly ServiceError BrokerUnavailable =
        new(nameof(BrokerUnavailable), "RabbitMQ can't be reached right now, so nothing was requeued. Try again in a moment.");
}

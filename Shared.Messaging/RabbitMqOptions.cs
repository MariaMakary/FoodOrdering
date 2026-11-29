namespace Shared.Messaging;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";
    public const string DefaultDeadLetterExchangeName = "food.dlx";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string VirtualHost { get; set; } = "/";
    public string ExchangeName { get; set; } = string.Empty;
    public string DeadLetterExchangeName { get; set; } = DefaultDeadLetterExchangeName;
    public int RetryCount { get; set; } = 3;
    public int ConsumerRetryCount { get; set; } = 5;
    public TimeSpan ConsumerRetryDelay { get; set; } = TimeSpan.FromMilliseconds(200);
}

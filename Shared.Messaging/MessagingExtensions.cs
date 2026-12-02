using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Shared.Messaging;

public static class MessagingExtensions
{
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host), "RabbitMq:Host is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Username), "RabbitMq:Username is missing. Set it in appsettings.Development.json.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Password), "RabbitMq:Password is missing. Set it in appsettings.Development.json.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.ExchangeName), "RabbitMq:ExchangeName is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.DeadLetterExchangeName), "RabbitMq:DeadLetterExchangeName is missing.")
            .Validate(o => o.ConsumerRetryCount >= 1, "RabbitMq:ConsumerRetryCount must be at least 1.")
            .ValidateOnStart();

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddHostedService<RabbitMqTopologyInitializer>();
        services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>(RabbitMqHealthCheck.Name);

        return services;
    }
}

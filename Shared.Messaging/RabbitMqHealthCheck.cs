using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Shared.Messaging;

public sealed class RabbitMqHealthCheck(RabbitMqConnection connection) : IHealthCheck
{
    public const string Name = "rabbitmq";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        HealthCheckResult result = connection.IsOpen
            ? HealthCheckResult.Healthy("The RabbitMQ connection is open.")
            : new HealthCheckResult(context.Registration.FailureStatus, "The RabbitMQ connection is not open.");

        return Task.FromResult(result);
    }
}

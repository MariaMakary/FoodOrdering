using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RabbitMQ.Client;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.UnitTests.Messaging;

public class RabbitMqHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ShouldBeHealthy_WhenTheConnectionIsOpen()
    {
        var check = new RabbitMqHealthCheck(ConnectionWith(isOpen: true));

        HealthCheckResult result = await check.CheckHealthAsync(ContextFor(check, HealthStatus.Unhealthy));

        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Description.ShouldBe("The RabbitMQ connection is open.");
    }

    [Fact]
    public async Task CheckHealthAsync_ShouldBeUnhealthy_WhenTheConnectionIsClosed()
    {
        var check = new RabbitMqHealthCheck(ConnectionWith(isOpen: false));

        HealthCheckResult result = await check.CheckHealthAsync(ContextFor(check, HealthStatus.Unhealthy));

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldBe("The RabbitMQ connection is not open.");
    }

    [Fact]
    public async Task CheckHealthAsync_ShouldBeUnhealthyWithoutConnecting_WhenTheConnectionWasNeverOpened()
    {
        var check = new RabbitMqHealthCheck(new RabbitMqConnection(
            Options.Create(new RabbitMqOptions { Host = "rabbitmq.invalid", RetryCount = 0 }),
            Substitute.For<IHostEnvironment>(),
            NullLogger<RabbitMqConnection>.Instance));

        Task<HealthCheckResult> pending = check.CheckHealthAsync(ContextFor(check, HealthStatus.Unhealthy));

        pending.IsCompletedSuccessfully.ShouldBeTrue();
        (await pending).Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckHealthAsync_ShouldUseTheRegisteredFailureStatus_WhenTheConnectionIsNotOpen()
    {
        var check = new RabbitMqHealthCheck(ConnectionWith(isOpen: false));

        HealthCheckResult result = await check.CheckHealthAsync(ContextFor(check, HealthStatus.Degraded));

        result.Status.ShouldBe(HealthStatus.Degraded);
    }

    private static RabbitMqConnection ConnectionWith(bool isOpen)
    {
        IConnection connection = Substitute.For<IConnection>();
        connection.IsOpen.Returns(isOpen);

        return new RabbitMqConnection(
            connection,
            Options.Create(new RabbitMqOptions()),
            Substitute.For<IHostEnvironment>(),
            NullLogger<RabbitMqConnection>.Instance);
    }

    private static HealthCheckContext ContextFor(IHealthCheck check, HealthStatus failureStatus) => new()
    {
        Registration = new HealthCheckRegistration(RabbitMqHealthCheck.Name, check, failureStatus, tags: null)
    };
}

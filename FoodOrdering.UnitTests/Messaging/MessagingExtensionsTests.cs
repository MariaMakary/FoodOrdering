using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.UnitTests.Messaging;

public class MessagingExtensionsTests
{
    [Fact]
    public void AddRabbitMq_ShouldRegisterTheRabbitMqHealthCheck()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddRabbitMq(configuration)
            .BuildServiceProvider();

        HealthCheckRegistration registration = services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .ShouldHaveSingleItem();

        registration.Name.ShouldBe(RabbitMqHealthCheck.Name);
        registration.FailureStatus.ShouldBe(HealthStatus.Unhealthy);
    }
}

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Messaging;
using Testcontainers.RabbitMq;

namespace FoodOrdering.IntegrationTests.Infrastructure;

public sealed class RabbitMqFixture : IAsyncLifetime
{
    public const string ExchangeName = "food.events";

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername("test")
        .WithPassword("test")
        .Build();

    public IHost CreateHost(Action<IServiceCollection>? configure = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = "FoodOrdering.IntegrationTests"
        });

        builder.Configuration.AddInMemoryCollection(Settings());

        builder.Services.AddRabbitMq(builder.Configuration);
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    public Dictionary<string, string?> Settings() => new()
    {
        ["RabbitMq:Host"] = _rabbitMq.Hostname,
        ["RabbitMq:Port"] = _rabbitMq.GetMappedPublicPort(5672).ToString(),
        ["RabbitMq:Username"] = "test",
        ["RabbitMq:Password"] = "test",
        ["RabbitMq:ExchangeName"] = ExchangeName
    };

    public Task InitializeAsync() => _rabbitMq.StartAsync();

    public Task DisposeAsync() => _rabbitMq.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class RabbitMqCollection : ICollectionFixture<RabbitMqFixture>
{
    public const string Name = "RabbitMq";
}

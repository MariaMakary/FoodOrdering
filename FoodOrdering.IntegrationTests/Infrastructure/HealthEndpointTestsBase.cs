using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Infrastructure;

public abstract class HealthEndpointTestsBase(PostgresFixture postgres, RabbitMqFixture rabbitMq)
{
    protected const string HealthPath = "/health";

    protected PostgresFixture Postgres { get; } = postgres;

    protected abstract Task<string> CreateDatabaseAsync();

    protected abstract void AddAppServices(IServiceCollection services, string connectionString);

    protected abstract void UseErrorPages(WebApplication app);

    protected virtual void MapAppEndpoints(WebApplication app)
    {
    }

    protected abstract void MapHealthEndpoint(WebApplication app);

    [Fact]
    public async Task MapHealthEndpoint_ShouldReturnHealthyJsonWithTheDatabaseAndRabbitMq_WhenBothAreUp()
    {
        await using WebApplication app = await StartAsync(await CreateDatabaseAsync());

        HttpResponseMessage response = await app.GetTestClient().GetAsync(HealthPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        using JsonDocument report = await ReadReportAsync(response);
        StatusOf(report.RootElement).ShouldBe("Healthy");
        JsonElement entries = report.RootElement.GetProperty("entries");
        entries.EnumerateObject().Select(e => e.Name).ShouldBe(["database", RabbitMqHealthCheck.Name], ignoreOrder: true);
        StatusOf(entries.GetProperty("database")).ShouldBe("Healthy");
        StatusOf(entries.GetProperty(RabbitMqHealthCheck.Name)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task MapHealthEndpoint_ShouldReturnServiceUnavailableJsonWithRabbitMqUnhealthy_WhenTheRabbitMqConnectionIsClosed()
    {
        await using WebApplication app = await StartAsync(await CreateDatabaseAsync());
        IConnection connection = await app.Services.GetRequiredService<RabbitMqConnection>().GetAsync();
        await connection.CloseAsync();

        HttpResponseMessage response = await app.GetTestClient().GetAsync(HealthPath);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        using JsonDocument report = await ReadReportAsync(response);
        StatusOf(report.RootElement).ShouldBe("Unhealthy");
        JsonElement entries = report.RootElement.GetProperty("entries");
        StatusOf(entries.GetProperty(RabbitMqHealthCheck.Name)).ShouldBe("Unhealthy");
        StatusOf(entries.GetProperty("database")).ShouldBe("Healthy");
    }

    [Fact]
    public async Task MapHealthEndpoint_ShouldReturnServiceUnavailableJsonWithTheDatabaseUnhealthy_WhenTheDatabaseIsNotReachable()
    {
        string missingDatabase = new NpgsqlConnectionStringBuilder(await CreateDatabaseAsync())
        {
            Database = $"missing_{Guid.NewGuid():N}"
        }.ConnectionString;
        await using WebApplication app = await StartAsync(missingDatabase);

        HttpResponseMessage response = await app.GetTestClient().GetAsync(HealthPath);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using JsonDocument report = await ReadReportAsync(response);
        JsonElement entries = report.RootElement.GetProperty("entries");
        StatusOf(entries.GetProperty("database")).ShouldBe("Unhealthy");
        StatusOf(entries.GetProperty(RabbitMqHealthCheck.Name)).ShouldBe("Healthy");
    }

    protected async Task<WebApplication> StartAsync(string connectionString)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(rabbitMq.Settings());
        builder.Services.AddRabbitMq(builder.Configuration);
        AddAppServices(builder.Services, connectionString);

        WebApplication app = builder.Build();
        UseErrorPages(app);
        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        MapAppEndpoints(app);
        MapHealthEndpoint(app);

        await app.StartAsync();
        return app;
    }

    private static async Task<JsonDocument> ReadReportAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static string? StatusOf(JsonElement element) => element.GetProperty("status").GetString();
}

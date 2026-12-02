using Client.Web;
using Client.Web.Data;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FoodOrdering.IntegrationTests.Client;

[Collection(PostgresAndRabbitMqCollection.Name)]
public class HealthCheckExtensionsTests(PostgresFixture postgres, RabbitMqFixture rabbitMq)
    : HealthEndpointTestsBase(postgres, rabbitMq)
{
    protected override async Task<string> CreateDatabaseAsync()
    {
        await using ClientDbContext context = await Postgres.CreateDbContextAsync<ClientDbContext>();
        return context.Database.GetConnectionString()!;
    }

    protected override void AddAppServices(IServiceCollection services, string connectionString)
    {
        services.AddDbContext<ClientDbContext>(options => options.UseNpgsql(connectionString));
        services.AddClientIdentity();
        services.AddAuthorization();
        services.AddClientHealthChecks(connectionString);
    }

    protected override void UseErrorPages(WebApplication app) => app.UseErrorPages();

    protected override void MapHealthEndpoint(WebApplication app) => app.MapHealthEndpoint();
}

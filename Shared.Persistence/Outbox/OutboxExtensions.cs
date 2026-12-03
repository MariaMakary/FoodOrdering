using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Shared.Persistence.Outbox;

public static class OutboxExtensions
{
    public static ModelBuilder AddOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        return modelBuilder;
    }

    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.AddOptions<OutboxOptions>()
            .BindConfiguration(OutboxOptions.SectionName)
            .Validate(o => o.PollInterval > TimeSpan.Zero, "Outbox:PollInterval must be more than zero.")
            .Validate(o => o.BatchSize > 0, "Outbox:BatchSize must be more than zero.")
            .ValidateOnStart();
        services.AddScoped<IOutbox, EfOutbox<TContext>>();
        services.AddSingleton<OutboxDispatcher<TContext>>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatcher<TContext>>());

        return services;
    }
}

using System.Text.Json.Serialization;
using Client.Web.Data;
using Client.Web.Hubs;
using Client.Web.Messaging;
using Client.Web.Messaging.Consumers;
using Client.Web.Models.Identity;
using Client.Web.Options;
using Client.Web.Repositories;
using Client.Web.Services;
using Microsoft.AspNetCore.Identity;
using Shared.Messaging;

namespace Client.Web;

public static class ServiceExtensions
{
    public const string AuthCookieName = "FoodOrdering.Client.Auth";

    public static IServiceCollection AddClientIdentity(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<ClientDbContext>()
            .AddDefaultTokenProviders()
            .AddClaimsPrincipalFactory<ClientClaimsPrincipalFactory>();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = AuthCookieName;
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
        });

        return services;
    }

    public static IServiceCollection AddClientServices(this IServiceCollection services)
    {
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IRatingRepository, RatingRepository>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<IOrderStatusRepository, OrderStatusRepository>();
        services.AddScoped<IOrderStatusService, OrderStatusService>();
        services.AddScoped<IMenuSyncRepository, MenuSyncRepository>();
        services.AddScoped<IMenuSyncService, MenuSyncService>();
        services.AddScoped<IMessageLogWriter, MessageLogWriter>();
        services.AddClientAi();

        services.AddClientSignalR();

        services.AddHostedService<OrderStatusChangedConsumer>();
        services.AddHostedService<MenuItemUpdatedConsumer>();

        return services;
    }

    public static IServiceCollection AddClientAi(this IServiceCollection services)
    {
        services.AddOptions<AiOptions>()
            .BindConfiguration(AiOptions.SectionName)
            .Validate(o => o.IsValid, $"{AiOptions.SectionName}:BaseUrl must be an absolute URL and {AiOptions.SectionName}:Timeout must be between 0 and {AiOptions.MaxTimeout.TotalSeconds} seconds.")
            .ValidateOnStart();
        services.AddMemoryCache();
        services.AddHttpClient<IAiService, AiService>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<IRecommendationService, RecommendationService>();

        return services;
    }

    public static IServiceCollection AddClientHealthChecks(this IServiceCollection services, string connectionString)
    {
        services.AddHealthChecks()
            .AddNpgSql(connectionString, name: HealthCheckExtensions.DatabaseCheckName);

        return services;
    }

    public static IServiceCollection AddClientSignalR(this IServiceCollection services)
    {
        services.AddSignalR()
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
        services.AddSingleton<IOrderNotifier, OrderHubNotifier>();

        return services;
    }
}

using System.Text.Json.Serialization;
using Admin.Web.Data;
using Admin.Web.Hubs;
using Admin.Web.Messaging;
using Admin.Web.Messaging.Consumers;
using Admin.Web.Models.Identity;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shared.Contracts.Formatting;
using Shared.Contracts.Security;
using Shared.Messaging;

namespace Admin.Web;

public static class ServiceExtensions
{
    public const string AuthCookieName = "FoodOrdering.Admin.Auth";
    public const string LoginPath = "/Account/Login";
    public const string AccessDeniedPath = "/Account/AccessDenied";
    public static readonly TimeSpan SessionCheckInterval = TimeSpan.FromMinutes(1);

    public static IMvcBuilder AddAdminMvc(this IServiceCollection services) =>
        services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

    public static IServiceCollection AddAdminIdentity(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = SignInLockout.MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = SignInLockout.Duration;
            })
            .AddEntityFrameworkStores<AdminDbContext>()
            .AddDefaultTokenProviders()
            .AddClaimsPrincipalFactory<AdminClaimsPrincipalFactory>();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = AuthCookieName;
            options.LoginPath = LoginPath;
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = AccessDeniedPath;
        });

        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = SessionCheckInterval);

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AdminPolicies.CanManageOrders, policy => policy.RequireRole(AdminRoles.Admin, AdminRoles.Staff))
            .AddPolicy(AdminPolicies.CanViewReports, policy => policy.RequireRole(AdminRoles.Admin, AdminRoles.Manager))
            .AddPolicy(AdminPolicies.AdminOnly, policy => policy.RequireRole(AdminRoles.Admin));

        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);

        return services;
    }

    public static IServiceCollection AddAdminServices(this IServiceCollection services)
    {
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddOptions<MenuOptions>()
            .BindConfiguration(MenuOptions.SectionName)
            .Validate(o => Uri.TryCreate(o.PhotoBaseUrl, UriKind.Absolute, out _), "Menu:PhotoBaseUrl must be a full URL, for example http://localhost:5115.")
            .Validate(o => o.MaxPhotoBytes > 0, "Menu:MaxPhotoBytes must be more than 0.")
            .ValidateOnStart();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();
        services.AddScoped<IMenuPhotoStorage, MenuPhotoStorage>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddOptions<RestaurantOptions>()
            .BindConfiguration(RestaurantOptions.SectionName)
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _), "Restaurant:TimeZone must be a known time zone, for example Asia/Beirut.")
            .ValidateOnStart();
        services.AddSingleton(sp => RestaurantTime.FromId(sp.GetRequiredService<IOptions<RestaurantOptions>>().Value.TimeZone));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderCancellationService, OrderCancellationService>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IRatingRepository, RatingRepository>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<IMessageLogWriter, MessageLogWriter>();
        services.AddScoped<IMessageLogRepository, MessageLogRepository>();
        services.AddScoped<IMessageLogService, MessageLogService>();
        services.AddScoped<IDeadLetterQueue, DeadLetterService>();

        services.AddHostedService<OrderPlacedConsumer>();
        services.AddHostedService<PaymentCompletedConsumer>();
        services.AddHostedService<OrderCancelledConsumer>();
        services.AddHostedService<DishRatedConsumer>();

        services.AddAdminSignalR();

        return services;
    }

    public static IServiceCollection AddAdminSignalR(this IServiceCollection services)
    {
        services.AddSignalR()
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
        services.AddSingleton<IAdminNotifier, AdminHubNotifier>();

        return services;
    }

    public static IServiceCollection AddAdminHealthChecks(this IServiceCollection services, string connectionString)
    {
        services.AddHealthChecks()
            .AddNpgSql(connectionString, name: HealthCheckExtensions.DatabaseCheckName);

        return services;
    }
}

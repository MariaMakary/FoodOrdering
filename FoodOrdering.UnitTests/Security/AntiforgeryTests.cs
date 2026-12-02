using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace FoodOrdering.UnitTests.Security;

public class AntiforgeryTests
{
    private static readonly string[] AllowedWithoutToken = ["Client.Web.Controllers.PaymentController.Webhook"];

    public static TheoryData<string> Apps => ["Client", "Admin"];

    [Theory]
    [MemberData(nameof(Apps))]
    public void AddMvc_ShouldCheckTheAntiforgeryTokenOnEveryUnsafeRequest_WhenTheAppStarts(string app)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (app == "Client")
        {
            global::Client.Web.ServiceExtensions.AddClientMvc(services);
        }
        else
        {
            global::Admin.Web.ServiceExtensions.AddAdminMvc(services);
        }

        using ServiceProvider provider = services.BuildServiceProvider();
        MvcOptions options = provider.GetRequiredService<IOptions<MvcOptions>>().Value;

        options.Filters.OfType<AutoValidateAntiforgeryTokenAttribute>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Controllers_ShouldOnlySkipTheAntiforgeryToken_WhenTheActionIsTheStripeWebhook()
    {
        List<string> skipped = UnsafeActions()
            .Where(a => a.Method.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>() is not null
                        || a.Controller.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>() is not null)
            .Select(a => $"{a.Controller.FullName}.{a.Method.Name}")
            .ToList();

        skipped.ShouldBe(AllowedWithoutToken);
    }

    [Fact]
    public void Controllers_ShouldHaveUnsafeActionsToCheck()
    {
        UnsafeActions().Count.ShouldBeGreaterThan(30);
    }

    private static List<(Type Controller, MethodInfo Method)> UnsafeActions() =>
        new[] { typeof(global::Client.Web.ServiceExtensions).Assembly, typeof(global::Admin.Web.ServiceExtensions).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => typeof(Controller).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttributes<HttpMethodAttribute>()
                    .Any(http => http.HttpMethods.Any(verb => verb is not ("GET" or "HEAD" or "OPTIONS" or "TRACE"))))
                .Select(method => (type, method)))
            .ToList();
}

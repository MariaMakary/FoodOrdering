using Client.Web;
using Client.Web.Data;
using Client.Web.Hubs;
using Client.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Messaging;
using Shared.Persistence;
using Shared.Persistence.Outbox;
using Shared.Persistence.ProcessedMessages;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddRabbitMq(builder.Configuration);

var clientDbConnection = builder.Configuration.GetConnectionString("ClientDb")
    ?? throw new InvalidOperationException("ConnectionStrings:ClientDb is missing. Set it in appsettings.Development.json.");

builder.Services.AddDbContext<ClientDbContext>(options => options.UseNpgsql(clientDbConnection));
builder.Services.AddOutbox<ClientDbContext>();
builder.Services.AddProcessedMessages<ClientDbContext, ProcessedMessage>();

builder.Services.AddClientIdentity();
builder.Services.AddClientServices();
builder.Services.AddClientPayments(builder.Configuration);
builder.Services.AddClientHealthChecks(clientDbConnection);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.MigrateDatabaseAsync<ClientDbContext>();
}

await IdentitySeeder.SeedRolesAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await DemoSeeder.SeedAsync(app.Services);
}

app.UseErrorPages();

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<OrderHub>(OrderHub.Path);
app.MapHealthEndpoint();

app.Run();

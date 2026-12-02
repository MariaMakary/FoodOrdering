using Admin.Web;
using Admin.Web.Data;
using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using Shared.Messaging;
using Shared.Persistence;
using Shared.Persistence.Outbox;
using Shared.Persistence.ProcessedMessages;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddRabbitMq(builder.Configuration);

var adminDbConnection = builder.Configuration.GetConnectionString("AdminDb")
    ?? throw new InvalidOperationException("ConnectionStrings:AdminDb is missing. Set it in appsettings.Development.json.");

builder.Services.AddDbContext<AdminDbContext>(options => options.UseNpgsql(adminDbConnection));
builder.Services.AddOutbox<AdminDbContext>();
builder.Services.AddProcessedMessages<AdminDbContext, ProcessedMessage>();

builder.Services.AddAdminIdentity();
builder.Services.AddAdminServices();
builder.Services.AddAdminHealthChecks(adminDbConnection);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.MigrateDatabaseAsync<AdminDbContext>();
}

await IdentitySeeder.SeedRolesAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await IdentitySeeder.SeedDemoUsersAsync(app.Services);
    await DemoSeeder.SeedAsync(app.Services);
}

app.UseErrorPages();

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<AdminHub>(AdminHub.Path);
app.MapHealthEndpoint();

app.Run();

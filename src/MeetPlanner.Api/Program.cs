using System.Text.Json.Serialization;
using MeetPlanner.Api;
using MeetPlanner.Api.Data;
using MeetPlanner.Api.Features;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddAccounts();
builder.Services.AddDbContext<PlannerDb>(options =>
    // Retries cover the moment when a sleeping database wakes up.
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"), postgres => postgres.EnableRetryOnFailure()));
builder.Services.AddDataProtection().SetApplicationName("meet-planner").PersistKeysToDbContext<PlannerDb>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// Malformed requests get a plain 400 in every environment, not a developer error page.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

// Safe while the app runs on one server. With more, run migrations as a separate deployment step.
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<PlannerDb>().Database.MigrateAsync();

app.UseHostProxy();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}
app.UseSecurityHeaders();
app.UseStatusCodePages();
app.UseWebApp();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

var api = app.MapGroup("/api");
// Does not touch the database: constant checks would keep it awake and use up its free hours.
api.MapGet("/health", () => "ok");
api.MapAccounts();
var signedIn = api.MapGroup("").RequireAuthorization();
signedIn.MapTraining();
signedIn.MapMeets();

app.Run();

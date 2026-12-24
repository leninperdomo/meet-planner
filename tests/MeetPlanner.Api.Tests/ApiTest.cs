using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MeetPlanner.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MeetPlanner.Api.Tests;

/// <summary>Each test gets its own PostgreSQL database, built by the real migrations and dropped afterwards.</summary>
public abstract class ApiTest : IAsyncLifetime
{
    private static readonly string Server = Environment.GetEnvironmentVariable("MEETPLANNER_TEST_DB")
        ?? "Host=127.0.0.1;Port=5433;Username=meetplanner";

    protected readonly WebApplicationFactory<Program> App = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Default", $"{Server};Database=test_{Guid.NewGuid():N};Pooling=false"));

    protected readonly HttpClient Http;

    public ApiTest() => Http = App.CreateClient();

    public virtual Task InitializeAsync() => SignUp(Http, "lifter@example.com");

    protected static async Task SignUp(HttpClient http, string email) =>
        await Json(await http.PostAsJsonAsync("/api/account/register", new { email, password = "correct horse" }));

    public async Task DisposeAsync()
    {
        using (var scope = App.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<PlannerDb>().Database.EnsureDeletedAsync();
        await App.DisposeAsync();
    }

    protected static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    protected static object Set(string lift = "Squat", string? date = null, decimal weight = 150, string unit = "Kg", int reps = 5) =>
        new { lift, performedOn = date ?? Today, weight, unit, reps };

    protected static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }

    protected async Task<JsonElement> Post(string url, object body, HttpStatusCode expected = HttpStatusCode.Created) =>
        await Json(await Http.PostAsJsonAsync(url, body), expected);

    protected async Task<JsonElement> Get(string url) => await Json(await Http.GetAsync(url));

    protected async Task<int> CreateMeet() => (await Post("/api/meets", new
    {
        name = "Chicago Open", date = "2027-03-06", strategy = "Standard", squatMaxKg = 200, benchMaxKg = 120, deadliftMaxKg = 240,
    })).GetProperty("id").GetInt32();

    protected Task<HttpResponseMessage> Record(int meet, string lift, int number, decimal weightKg, bool good) =>
        Http.PutAsJsonAsync($"/api/meets/{meet}/attempts/{lift}/{number}", new { weightKg, good });
}

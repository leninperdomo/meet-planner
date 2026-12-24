using System.Net;
using System.Net.Http.Json;
using MeetPlanner.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MeetPlanner.Api.Tests;

public sealed class AccountTests : ApiTest
{
    private static object Login(string email = "lifter@example.com", string password = "correct horse") => new { email, password };

    private Task<HttpResponseMessage> Send(string path, object? body = null) => Http.PostAsJsonAsync($"/api/account/{path}", body);

    [Fact]
    public async Task Everything_but_signing_in_needs_an_account()
    {
        var stranger = App.CreateClient();
        foreach (var url in new[] { "/api/sets", "/api/progress/Squat", "/api/meets", "/api/meets/1", "/api/account" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync("/api/sets", Set())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.DeleteAsync("/api/account")).StatusCode);
    }

    [Fact]
    public async Task One_account_cannot_see_or_change_anothers_data()
    {
        var set = (await Post("/api/sets", Set())).GetProperty("id").GetInt32();
        var meet = await CreateMeet();

        var other = App.CreateClient();
        await SignUp(other, "other@example.com");
        Assert.Equal("[]", await other.GetStringAsync("/api/sets"));
        Assert.Equal("[]", await other.GetStringAsync("/api/progress/Squat"));
        Assert.Equal("[]", await other.GetStringAsync("/api/meets"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/meets/{meet}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/sets/{set}", Set(weight: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/sets/{set}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/meets/{meet}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/api/meets/{meet}/attempts/Squat/1", new { weightKg = 180, good = true })).StatusCode);
        // A new meet must not plan from someone else's training.
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/meets",
            new { name = "Meet", date = "2027-03-06", strategy = "Standard", benchMaxKg = 100, deadliftMaxKg = 200 })).StatusCode);

        Assert.Equal(150, (await Get("/api/sets"))[0].GetProperty("weightKg").GetDecimal());
    }

    [Fact]
    public async Task Signs_out_and_back_in()
    {
        Assert.Equal("lifter@example.com", (await Get("/api/account")).GetProperty("email").GetString());
        await Send("logout");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Http.GetAsync("/api/account")).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await Send("login", Login(password: "wrong password"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("login", Login(email: "nobody@example.com"))).StatusCode);
        var response = await Send("login", Login(email: " LIFTER@example.com "));
        await Json(response);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Theory]
    [InlineData("LIFTER@example.com", "another password", "email")]
    [InlineData("not an email", "another password", "email")]
    [InlineData("new@example.com", "short", "password")]
    [InlineData(null, null, "email")]
    public async Task Rejects_bad_sign_ups(string? email, string? password, string field)
    {
        var problem = await Json(await Send("register", new { email, password }), HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
    }

    [Fact]
    public async Task Locks_an_account_after_repeated_wrong_passwords()
    {
        for (var i = 0; i < 5; i++) await Send("login", Login(password: "wrong password"));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Send("login", Login())).StatusCode);
    }

    [Fact]
    public async Task Limits_how_fast_one_address_can_try_to_sign_in()
    {
        var results = new List<HttpStatusCode>();
        for (var i = 0; i < 20; i++) results.Add((await Send("login", Login(email: $"guess{i}@example.com"))).StatusCode);
        // Signing up in the test setup used one of the 20 allowed calls.
        Assert.All(results[..19], status => Assert.Equal(HttpStatusCode.BadRequest, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, results[19]);
    }

    [Fact]
    public async Task Deleting_an_account_removes_its_data_and_ends_other_sessions()
    {
        await Post("/api/sets", Set());
        await CreateMeet();
        var phone = App.CreateClient();
        await Json(await phone.PostAsJsonAsync("/api/account/login", Login()));

        Assert.Equal(HttpStatusCode.NoContent, (await Http.DeleteAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsJsonAsync("/api/sets", Set())).StatusCode);

        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlannerDb>();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Sets.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.Set<Attempt>().CountAsync());
    }

    [Fact]
    public async Task Each_demo_visitor_gets_a_private_copy()
    {
        var (first, second) = (App.CreateClient(), App.CreateClient());
        Assert.True((await Json(await first.PostAsync("/api/account/demo", null))).GetProperty("isDemo").GetBoolean());
        await Json(await second.PostAsync("/api/account/demo", null));

        var meets = await Json(await first.GetAsync("/api/meets"));
        Assert.Equal(2, meets.GetArrayLength());
        var past = await Json(await first.GetAsync($"/api/meets/{meets[1].GetProperty("id").GetInt32()}"));
        Assert.True(past.GetProperty("totalKg").GetDecimal() > 0);
        foreach (var lift in new[] { "Squat", "Bench", "Deadlift" })
            Assert.Equal(16, (await Json(await first.GetAsync($"/api/progress/{lift}"))).GetArrayLength());

        await first.DeleteAsync($"/api/meets/{meets[0].GetProperty("id").GetInt32()}");
        Assert.Equal(1, (await Json(await first.GetAsync("/api/meets"))).GetArrayLength());
        Assert.Equal(2, (await Json(await second.GetAsync("/api/meets"))).GetArrayLength());
    }

    [Fact]
    public async Task Starting_a_demo_clears_expired_demos_only()
    {
        var (expired, recent) = (App.CreateClient(), App.CreateClient());
        await Json(await expired.PostAsync("/api/account/demo", null));
        using (var scope = App.Services.CreateScope())
        {
            // Age every account, so this also proves that real accounts are kept.
            var old = DateTimeOffset.UtcNow.AddHours(-25);
            await scope.ServiceProvider.GetRequiredService<PlannerDb>().Users
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.CreatedAt, old));
        }
        await Json(await recent.PostAsync("/api/account/demo", null));
        await Json(await App.CreateClient().PostAsync("/api/account/demo", null));

        Assert.Equal(HttpStatusCode.Unauthorized, (await expired.GetAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await recent.GetAsync("/api/account")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Http.GetAsync("/api/account")).StatusCode);
    }
}

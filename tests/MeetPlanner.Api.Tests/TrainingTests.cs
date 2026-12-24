using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MeetPlanner.Api.Tests;

public sealed class TrainingTests : ApiTest
{
    [Fact]
    public async Task Logs_edits_lists_and_deletes_a_set()
    {
        var id = (await Post("/api/sets", Set())).GetProperty("id").GetInt32();
        await Post("/api/sets", Set(lift: "Bench"));

        var edited = await Json(await Http.PutAsJsonAsync($"/api/sets/{id}", Set(weight: 160, reps: 3)));
        Assert.Equal(160, edited.GetProperty("weightKg").GetDecimal());
        Assert.Equal(176, edited.GetProperty("estimatedMaxKg").GetDecimal());

        Assert.Equal(id, Assert.Single((await Get("/api/sets?lift=Squat")).EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(2, (await Get("/api/sets")).GetArrayLength());

        Assert.Equal(HttpStatusCode.NoContent, (await Http.DeleteAsync($"/api/sets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.DeleteAsync($"/api/sets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.PutAsJsonAsync($"/api/sets/{id}", Set())).StatusCode);
    }

    [Fact]
    public async Task Pounds_survive_storage_unchanged()
    {
        foreach (var lb in new[] { 2.5m, 225m, 317.5m, 1000m }) await Post("/api/sets", Set(weight: lb, unit: "Lb"));

        var sets = (await Get("/api/sets")).EnumerateArray().Reverse().ToList();
        Assert.Equal([2.5m, 225m, 317.5m, 1000m], sets.Select(s => s.GetProperty("weightLb").GetDecimal()));
        Assert.All(sets, s => Assert.Equal("Lb", s.GetProperty("enteredUnit").GetString()));
    }

    [Theory]
    [InlineData("""{"lift":"Squat","performedOn":"2026-12-01","weight":0,"unit":"Kg","reps":5}""")]
    [InlineData("""{"lift":"Squat","performedOn":"2026-12-01","weight":700,"unit":"Kg","reps":5}""")]
    [InlineData("""{"lift":"Squat","performedOn":"2026-12-01","weight":79000000000000000000000000000,"unit":"Lb","reps":5}""")]
    [InlineData("""{"lift":"Squat","performedOn":"2026-12-01","weight":100,"unit":"Kg","reps":0}""")]
    [InlineData("""{"lift":"Squat","weight":100,"unit":"Kg","reps":5}""")]
    [InlineData("""{"lift":"Curl","performedOn":"2026-12-01","weight":100,"unit":"Kg","reps":5}""")]
    [InlineData("not json")]
    public async Task Rejects_bad_sets(string body)
    {
        var response = await Http.PostAsync("/api/sets", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await Get("/api/sets")).GetArrayLength());
    }

    [Fact]
    public async Task Progress_shows_each_days_best_estimate_and_skips_long_sets()
    {
        await Post("/api/sets", Set(date: "2026-11-08", weight: 160, reps: 1));
        await Post("/api/sets", Set(date: "2026-11-01", weight: 150, reps: 1));
        await Post("/api/sets", Set(date: "2026-11-01", weight: 150, reps: 5));
        await Post("/api/sets", Set(date: "2026-11-15", weight: 100, reps: 20));
        await Post("/api/sets", Set(lift: "Deadlift", date: "2026-11-01", weight: 250, reps: 1));

        var points = (await Get("/api/progress/Squat")).EnumerateArray()
            .Select(p => (p.GetProperty("date").GetString(), p.GetProperty("estimatedMaxKg").GetDecimal()));
        Assert.Equal([("2026-11-01", 175m), ("2026-11-08", 160m)], points);
        // Lift names in URLs are case-sensitive and match the names in responses.
        Assert.Equal(HttpStatusCode.BadRequest, (await Http.GetAsync("/api/progress/squat")).StatusCode);
    }
}

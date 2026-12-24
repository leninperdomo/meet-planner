using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MeetPlanner.Api.Tests;

public sealed class MeetTests : ApiTest
{
    [Fact]
    public async Task A_full_meet_runs_from_plan_to_total()
    {
        var id = await CreateMeet();
        var squat = (await Get($"/api/meets/{id}")).GetProperty("lifts")[0];
        Assert.Equal([180m, 192.5m, 200m], squat.GetProperty("attempts").EnumerateArray().Select(a => a.GetProperty("plannedKg").GetDecimal()));
        Assert.Equal(180, squat.GetProperty("suggestedNextKg").GetDecimal());

        squat = (await Json(await Record(id, "Squat", 1, 180, true))).GetProperty("lifts")[0];
        Assert.Equal(192.5m, squat.GetProperty("suggestedNextKg").GetDecimal());
        squat = (await Json(await Record(id, "Squat", 2, 192.5m, false))).GetProperty("lifts")[0];
        Assert.Equal(192.5m, squat.GetProperty("suggestedNextKg").GetDecimal());
        squat = (await Json(await Record(id, "Squat", 3, 192.5m, true))).GetProperty("lifts")[0];
        Assert.Equal(JsonValueKind.Null, squat.GetProperty("suggestedNextKg").ValueKind);

        var meet = await Json(await Record(id, "Bench", 1, 107.5m, true));
        Assert.Equal(JsonValueKind.Null, meet.GetProperty("totalKg").ValueKind);
        await Json(await Record(id, "Deadlift", 1, 215, true));

        // Read again, so this checks what was saved and not only what was returned.
        meet = await Get($"/api/meets/{id}");
        Assert.Equal(515, meet.GetProperty("totalKg").GetDecimal());
        Assert.Equal(192.5m, meet.GetProperty("lifts")[0].GetProperty("bestKg").GetDecimal());
    }

    [Fact]
    public async Task Enforces_attempt_order_and_weight_rules()
    {
        var id = await CreateMeet();
        Assert.Equal(HttpStatusCode.Conflict, (await Record(id, "Squat", 2, 190, true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(id, "Squat", 1, 181, true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(id, "Squat", 1, 1000, true)).StatusCode);
        await Json(await Record(id, "Squat", 1, 180, true));
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(id, "Squat", 2, 180, true)).StatusCode);

        // Fixing the latest attempt is allowed until the next one is recorded.
        await Json(await Record(id, "Squat", 1, 180, false));
        await Json(await Record(id, "Squat", 2, 180, true));
        Assert.Equal(HttpStatusCode.Conflict, (await Record(id, "Squat", 1, 180, true)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Record(id, "Squat", 4, 200, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Record(id, "7", 1, 200, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Record(id + 1, "Squat", 1, 180, true)).StatusCode);
    }

    [Fact]
    public async Task Plans_from_recent_training_when_no_max_is_given()
    {
        var old = DateTime.UtcNow.AddDays(-120).ToString("yyyy-MM-dd");
        await Post("/api/sets", Set(weight: 150, reps: 5));
        await Post("/api/sets", Set(date: old, weight: 300, reps: 1));
        await Post("/api/sets", Set(lift: "Bench", date: old, weight: 100, reps: 1));

        var request = new { name = "Meet", date = "2027-03-06", strategy = "Standard", benchMaxKg = (decimal?)null, deadliftMaxKg = 240 };
        var errors = (await Post("/api/meets", request, HttpStatusCode.BadRequest)).GetProperty("errors");
        Assert.Equal("benchMaxKg", Assert.Single(errors.EnumerateObject()).Name);

        var meet = await Post("/api/meets", request with { benchMaxKg = 100 });
        Assert.Equal(157.5m, meet.GetProperty("lifts")[0].GetProperty("attempts")[0].GetProperty("plannedKg").GetDecimal());
    }

    [Fact]
    public async Task Deletes_a_meet_with_its_attempts()
    {
        var id = await CreateMeet();
        Assert.Equal(1, (await Get("/api/meets")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await Http.DeleteAsync($"/api/meets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.GetAsync($"/api/meets/{id}")).StatusCode);
    }
}

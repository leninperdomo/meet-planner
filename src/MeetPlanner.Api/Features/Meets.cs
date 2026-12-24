using MeetPlanner.Api.Data;
using MeetPlanner.Core;
using Microsoft.EntityFrameworkCore;

namespace MeetPlanner.Api.Features;

/// <summary>Leave a max out to use the best estimate from the last 12 weeks of training.</summary>
public record MeetRequest(string? Name, DateOnly Date, Strategy Strategy,
    decimal? SquatMaxKg, decimal? BenchMaxKg, decimal? DeadliftMaxKg);

public record RecordAttemptRequest(decimal WeightKg, bool Good);

public record MeetSummary(int Id, string Name, DateOnly Date);

public record AttemptResponse(int Number, decimal PlannedKg, decimal? ActualKg, AttemptResult Result);

/// <summary>SuggestedNextKg is null once all three attempts are done.</summary>
public record LiftResponse(Lift Lift, List<AttemptResponse> Attempts, decimal? BestKg, decimal? SuggestedNextKg);

/// <summary>TotalKg is null until every lift has a good attempt.</summary>
public record MeetResponse(int Id, string Name, DateOnly Date, List<LiftResponse> Lifts, decimal? TotalKg);

public static class Meets
{
    private const int RecentTrainingDays = 7 * 12;
    private const decimal MaxWeightKg = 600;

    public static void MapMeets(this IEndpointRouteBuilder api)
    {
        api.MapGet("/meets", (PlannerDb db) => db.Meets
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id)
            .Select(m => new MeetSummary(m.Id, m.Name, m.Date))
            .ToListAsync());

        api.MapGet("/meets/{id:int}", async (int id, PlannerDb db) =>
            await Find(db, id) is { } meet ? Results.Ok(ToResponse(meet)) : Results.NotFound());

        api.MapPost("/meets", Create);

        api.MapPut("/meets/{id:int}/attempts/{lift}/{number:int}", RecordAttempt);

        api.MapDelete("/meets/{id:int}", async (int id, PlannerDb db) =>
            await db.Meets.Where(m => m.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent());
    }

    private static async Task<IResult> Create(MeetRequest request, PlannerDb db, TimeProvider clock)
    {
        var name = request.Name?.Trim() ?? "";
        var errors = new Errors()
            .Require(name.Length is >= 1 and <= 100, "name", "Enter a name of up to 100 characters.")
            .Require(request.Date != default, "date", "Enter the date of the meet.");

        var since = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-RecentTrainingDays);
        var meet = new Meet { Name = name, Date = request.Date };

        foreach (var (lift, field, given) in new[]
        {
            (Lift.Squat, "squatMaxKg", request.SquatMaxKg),
            (Lift.Bench, "benchMaxKg", request.BenchMaxKg),
            (Lift.Deadlift, "deadliftMaxKg", request.DeadliftMaxKg),
        })
        {
            var max = given ?? await Training.BestMaxSince(db, lift, since);
            errors.Require(max is not null, field, "Enter a max, or log a recent set of 10 reps or fewer.");
            errors.Require(max is null or (>= MeetRules.MinimumKg and <= MaxWeightKg), field,
                $"The max must be from {MeetRules.MinimumKg} to {MaxWeightKg} kg.");
            if (errors.Any) continue;

            var plan = AttemptPlanner.Plan(max!.Value, request.Strategy);
            meet.Attempts.AddRange(new[] { plan.OpenerKg, plan.SecondKg, plan.ThirdKg }
                .Select((kg, i) => new Attempt { Lift = lift, Number = i + 1, PlannedKg = kg }));
        }
        if (errors.Any) return errors.ToResult();

        db.Meets.Add(meet);
        await db.SaveChangesAsync();
        return Results.Created($"/api/meets/{meet.Id}", ToResponse(meet));
    }

    /// <summary>Records an attempt. The latest one can be recorded again to fix a mistake.</summary>
    private static async Task<IResult> RecordAttempt(int id, Lift lift, int number, RecordAttemptRequest request, PlannerDb db)
    {
        if (await Find(db, id) is not { } meet) return Results.NotFound();

        var attempts = AttemptsFor(meet, lift);
        if (attempts.SingleOrDefault(a => a.Number == number) is not { } attempt) return Results.NotFound();

        var previous = attempts.SingleOrDefault(a => a.Number == number - 1);
        if (previous?.Result == AttemptResult.Pending)
            return Conflict($"Record attempt {number - 1} first.");
        if (attempts.Any(a => a.Number > number && a.Result != AttemptResult.Pending))
            return Conflict("Only the latest attempt can be changed.");

        var legal = previous is null
            ? MeetRules.IsLoadable(request.WeightKg)
            : MeetRules.IsLegalNext(previous.ActualKg!.Value, previous.Result == AttemptResult.Good, request.WeightKg);
        var errors = new Errors()
            .Require(request.WeightKg <= MaxWeightKg, "weightKg", $"The weight can be at most {MaxWeightKg} kg.")
            .Require(legal, "weightKg", previous is null
                ? $"Use a multiple of {MeetRules.IncrementKg} kg, at least {MeetRules.MinimumKg} kg."
                : $"Use a multiple of {MeetRules.IncrementKg} kg. The bar must go up after a good lift and cannot drop after a miss.");
        if (errors.Any) return errors.ToResult();

        attempt.ActualKg = request.WeightKg;
        attempt.Result = request.Good ? AttemptResult.Good : AttemptResult.Miss;
        await db.SaveChangesAsync();
        return Results.Ok(ToResponse(meet));
    }

    private static IResult Conflict(string message) =>
        Results.Problem(message, statusCode: StatusCodes.Status409Conflict);

    private static Task<Meet?> Find(PlannerDb db, int id) =>
        db.Meets.Include(m => m.Attempts).SingleOrDefaultAsync(m => m.Id == id);

    private static List<Attempt> AttemptsFor(Meet meet, Lift lift) =>
        [.. meet.Attempts.Where(a => a.Lift == lift).OrderBy(a => a.Number)];

    private static MeetResponse ToResponse(Meet meet)
    {
        var lifts = Enum.GetValues<Lift>().Select(lift => ToResponse(lift, AttemptsFor(meet, lift))).ToList();
        var total = lifts.All(l => l.BestKg is not null) ? lifts.Sum(l => l.BestKg) : null;
        return new MeetResponse(meet.Id, meet.Name, meet.Date, lifts, total);
    }

    private static LiftResponse ToResponse(Lift lift, List<Attempt> attempts)
    {
        var next = attempts.FirstOrDefault(a => a.Result == AttemptResult.Pending);
        var previous = attempts.LastOrDefault(a => a.Result != AttemptResult.Pending);
        decimal? suggestion = next is null ? null
            : previous is null ? next.PlannedKg
            : AttemptPlanner.SuggestNext(previous.ActualKg!.Value, previous.Result == AttemptResult.Good, next.PlannedKg);

        return new LiftResponse(lift,
            [.. attempts.Select(a => new AttemptResponse(a.Number, a.PlannedKg, a.ActualKg, a.Result))],
            attempts.Where(a => a.Result == AttemptResult.Good).Max(a => a.ActualKg),
            suggestion);
    }
}

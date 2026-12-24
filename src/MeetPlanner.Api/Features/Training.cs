using MeetPlanner.Api.Data;
using MeetPlanner.Core;
using Microsoft.EntityFrameworkCore;

namespace MeetPlanner.Api.Features;

public record SetRequest(Lift Lift, DateOnly PerformedOn, decimal Weight, WeightUnit Unit, int Reps, string? Notes);

public record SetResponse(int Id, Lift Lift, DateOnly PerformedOn, decimal WeightKg, decimal WeightLb,
    WeightUnit EnteredUnit, int Reps, string? Notes, decimal? EstimatedMaxKg);

public record ProgressPoint(DateOnly Date, decimal EstimatedMaxKg);

public static class Training
{
    private const decimal MaxWeightKg = 600;
    private const int MaxLoggedReps = 100;

    public static void MapTraining(this IEndpointRouteBuilder api)
    {
        api.MapGet("/sets", async (Lift? lift, PlannerDb db) =>
        {
            var sets = await db.Sets.AsNoTracking()
                .Where(s => lift == null || s.Lift == lift)
                .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.Id)
                .ToListAsync();
            return sets.Select(ToResponse);
        });

        api.MapPost("/sets", async (SetRequest request, PlannerDb db) =>
        {
            var errors = Validate(request);
            if (errors.Any) return errors.ToResult();

            var set = new TrainingSet();
            Apply(request, set);
            db.Sets.Add(set);
            await db.SaveChangesAsync();
            return Results.Created($"/api/sets/{set.Id}", ToResponse(set));
        });

        api.MapPut("/sets/{id:int}", async (int id, SetRequest request, PlannerDb db) =>
        {
            var errors = Validate(request);
            if (errors.Any) return errors.ToResult();
            if (await db.Sets.SingleOrDefaultAsync(s => s.Id == id) is not { } set) return Results.NotFound();

            Apply(request, set);
            await db.SaveChangesAsync();
            return Results.Ok(ToResponse(set));
        });

        api.MapDelete("/sets/{id:int}", async (int id, PlannerDb db) =>
            await db.Sets.Where(s => s.Id == id).ExecuteDeleteAsync() == 0 ? Results.NotFound() : Results.NoContent());

        // One point per training day: that day's best estimated max.
        api.MapGet("/progress/{lift}", async (Lift lift, PlannerDb db) =>
        {
            var sets = await db.Sets.AsNoTracking()
                .Where(s => s.Lift == lift && s.Reps <= OneRepMax.MaxReps)
                .ToListAsync();
            return sets.GroupBy(s => s.PerformedOn)
                .OrderBy(day => day.Key)
                .Select(day => new ProgressPoint(day.Key, day.Max(s => Round(OneRepMax.Estimate(s.WeightKg, s.Reps)))));
        });
    }

    /// <summary>The best estimated max from sets performed on or after a date, or null without any.</summary>
    public static async Task<decimal?> BestMaxSince(PlannerDb db, Lift lift, DateOnly since)
    {
        var sets = await db.Sets.AsNoTracking()
            .Where(s => s.Lift == lift && s.PerformedOn >= since && s.Reps <= OneRepMax.MaxReps)
            .ToListAsync();
        return sets.Count == 0 ? null : sets.Max(s => OneRepMax.Estimate(s.WeightKg, s.Reps));
    }

    public static decimal Round(decimal weight) => Math.Round(weight, 2, MidpointRounding.AwayFromZero);

    private static decimal ToKg(SetRequest r) => r.Unit == WeightUnit.Lb ? WeightUnits.LbToKg(r.Weight) : r.Weight;

    private static Errors Validate(SetRequest r) => new Errors()
        .Require(r.PerformedOn != default, "performedOn", "Enter the date of the set.")
        // The weight itself is checked first, so a huge number cannot overflow the conversion.
        .Require(r.Weight is >= 1 and <= 2000 && ToKg(r) <= MaxWeightKg, "weight", $"Enter a weight from 1 up to {MaxWeightKg} kg.")
        .Require(r.Reps is >= 1 and <= MaxLoggedReps, "reps", $"Enter 1 to {MaxLoggedReps} reps.")
        .Require(r.Notes is null || r.Notes.Length <= 500, "notes", "Keep notes to 500 characters.");

    private static void Apply(SetRequest r, TrainingSet set)
    {
        set.Lift = r.Lift;
        set.PerformedOn = r.PerformedOn;
        set.WeightKg = Math.Round(ToKg(r), 4);
        set.EnteredUnit = r.Unit;
        set.Reps = r.Reps;
        set.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
    }

    private static SetResponse ToResponse(TrainingSet s) => new(s.Id, s.Lift, s.PerformedOn,
        Round(s.WeightKg), Round(WeightUnits.KgToLb(s.WeightKg)), s.EnteredUnit, s.Reps, s.Notes,
        s.Reps <= OneRepMax.MaxReps ? Round(OneRepMax.Estimate(s.WeightKg, s.Reps)) : null);
}

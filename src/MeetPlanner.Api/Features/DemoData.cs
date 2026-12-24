using MeetPlanner.Api.Data;
using MeetPlanner.Core;

namespace MeetPlanner.Api.Features;

/// <summary>Made-up training and meets, dated around today so the charts always look current.</summary>
public static class DemoData
{
    private const int Weeks = 16;
    private static readonly int[] RepsByWeek = [5, 5, 3, 6];
    // How far each week's top set lands from the trend, in percent, so progress looks human.
    private static readonly decimal[] Wobble = [0, 0.6m, -1.2m, 0.4m, 1.1m, -0.8m, 0, 0.9m];

    private static readonly (Lift Lift, decimal StartMaxLb, decimal GainPerWeekLb, int DaysAgo)[] Program =
        [(Lift.Squat, 345, 2.6m, 5), (Lift.Bench, 228, 1.3m, 3), (Lift.Deadlift, 410, 2.9m, 1)];

    public static void AddTo(PlannerDb db, string userId, DateOnly today)
    {
        foreach (var (lift, start, gain, daysAgo) in Program)
        {
            for (var week = 0; week < Weeks; week++)
            {
                var reps = RepsByWeek[week % RepsByWeek.Length];
                var max = (start + gain * week) * (1 + Wobble[week % Wobble.Length] / 100);
                var topSet = Math.Round(max / (1 + reps / 30m) / 5) * 5;
                var date = today.AddDays(-7 * (Weeks - 1 - week) - daysAgo);
                db.Sets.Add(Set(userId, lift, date, topSet, reps, week == Weeks - 1 && lift == Lift.Squat ? "Belt on. Moved fast." : null));
                db.Sets.Add(Set(userId, lift, date, Math.Round(topSet * 0.8m / 5) * 5, 8, "Back-off set"));
            }
        }

        db.Meets.Add(Meet(userId, "Windy City Classic", today.AddDays(-7 * Weeks - 6), 155, 102.5m, 185, [true, true, false, true, true, true, true, false, true]));
        db.Meets.Add(Meet(userId, "Lakefront Open", today.AddDays(23), 175, 112.5m, 205, []));
    }

    private static TrainingSet Set(string userId, Lift lift, DateOnly date, decimal lb, int reps, string? notes) => new()
    {
        UserId = userId, Lift = lift, PerformedOn = date, WeightKg = Math.Round(WeightUnits.LbToKg(lb), 4),
        EnteredUnit = WeightUnit.Lb, Reps = reps, Notes = notes,
    };

    /// <summary>Results are in meet order. Lifters repeat a weight after a miss, as the planner suggests.</summary>
    private static Meet Meet(string userId, string name, DateOnly date, decimal squat, decimal bench, decimal deadlift, bool[] results)
    {
        var meet = new Meet { UserId = userId, Name = name, Date = date };
        foreach (var (lift, max) in new[] { (Lift.Squat, squat), (Lift.Bench, bench), (Lift.Deadlift, deadlift) })
        {
            var plan = AttemptPlanner.Plan(max, Strategy.Standard);
            decimal[] planned = [plan.OpenerKg, plan.SecondKg, plan.ThirdKg];
            Attempt? previous = null;
            for (var i = 0; i < planned.Length; i++)
            {
                var attempt = new Attempt { Lift = lift, Number = i + 1, PlannedKg = planned[i] };
                if (results.Length > 0)
                {
                    attempt.ActualKg = previous is null ? planned[i]
                        : AttemptPlanner.SuggestNext(previous.ActualKg!.Value, previous.Result == AttemptResult.Good, planned[i]);
                    attempt.Result = results[(int)lift * 3 + i] ? AttemptResult.Good : AttemptResult.Miss;
                }
                meet.Attempts.Add(attempt);
                previous = attempt;
            }
        }
        return meet;
    }
}

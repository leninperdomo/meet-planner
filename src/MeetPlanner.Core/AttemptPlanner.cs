namespace MeetPlanner.Core;

public enum Strategy { Conservative, Standard, Aggressive }

public sealed record AttemptPlan(decimal OpenerKg, decimal SecondKg, decimal ThirdKg);

public static class AttemptPlanner
{
    /// <summary>Plans three attempts from the lifter's current (estimated) one-rep max.</summary>
    public static AttemptPlan Plan(decimal oneRepMaxKg, Strategy strategy)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(oneRepMaxKg, MeetRules.MinimumKg);

        var (opener, second, third) = strategy switch
        {
            Strategy.Conservative => (0.88m, 0.93m, 0.98m),
            Strategy.Standard => (0.90m, 0.96m, 1.00m),
            Strategy.Aggressive => (0.92m, 0.98m, 1.03m),
            _ => throw new ArgumentOutOfRangeException(nameof(strategy)),
        };

        // Light lifts can round to the same weight, so force each attempt above the last.
        var first = MeetRules.RoundToLoadable(oneRepMaxKg * opener);
        var next = Math.Max(MeetRules.RoundToLoadable(oneRepMaxKg * second), first + MeetRules.IncrementKg);
        var last = Math.Max(MeetRules.RoundToLoadable(oneRepMaxKg * third), next + MeetRules.IncrementKg);
        return new AttemptPlan(first, next, last);
    }

    /// <summary>Suggests the next attempt: follow the plan after a good lift, repeat the weight after a miss.</summary>
    public static decimal SuggestNext(decimal previousKg, bool wasGoodLift, decimal plannedNextKg) =>
        wasGoodLift ? Math.Max(plannedNextKg, previousKg + MeetRules.IncrementKg) : previousKg;
}

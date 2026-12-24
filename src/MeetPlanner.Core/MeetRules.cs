namespace MeetPlanner.Core;

/// <summary>Simplified attempt rules. Record attempts, which allow smaller jumps, are not covered.</summary>
public static class MeetRules
{
    public const decimal IncrementKg = 2.5m;

    /// <summary>A 20 kg bar plus two 2.5 kg collars.</summary>
    public const decimal MinimumKg = 25m;

    public static bool IsLoadable(decimal kg) => kg >= MinimumKg && kg % IncrementKg == 0;

    /// <summary>After a good lift the bar must go up. After a miss it may stay the same, but never drop.</summary>
    public static bool IsLegalNext(decimal previousKg, bool wasGoodLift, decimal nextKg) =>
        IsLoadable(nextKg) && nextKg >= (wasGoodLift ? previousKg + IncrementKg : previousKg);

    public static decimal RoundToLoadable(decimal kg) =>
        Math.Max(MinimumKg, Math.Round(kg / IncrementKg, MidpointRounding.AwayFromZero) * IncrementKg);
}

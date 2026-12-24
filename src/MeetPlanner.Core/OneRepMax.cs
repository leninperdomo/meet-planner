namespace MeetPlanner.Core;

public static class OneRepMax
{
    /// <summary>Rep-max formulas drift badly on long sets, so those are rejected.</summary>
    public const int MaxReps = 10;

    /// <summary>Estimates a one-rep max with the Epley formula. A single is its own max.</summary>
    public static decimal Estimate(decimal weightKg, int reps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weightKg);
        ArgumentOutOfRangeException.ThrowIfLessThan(reps, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reps, MaxReps);

        return reps == 1 ? weightKg : weightKg * (1 + reps / 30m);
    }
}

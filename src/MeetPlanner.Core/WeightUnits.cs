namespace MeetPlanner.Core;

/// <summary>Weights are stored in kilograms. Pounds exist only for input and display.</summary>
public static class WeightUnits
{
    private const decimal KgPerLb = 0.45359237m;

    public static decimal LbToKg(decimal lb) => lb * KgPerLb;

    public static decimal KgToLb(decimal kg) => kg / KgPerLb;
}

using MeetPlanner.Core;

namespace MeetPlanner.Core.Tests;

public class CoreTests
{
    [Fact]
    public void Pounds_convert_to_kilograms_and_back()
    {
        Assert.Equal(102.06m, Math.Round(WeightUnits.LbToKg(225), 2));
        Assert.Equal(225m, Math.Round(WeightUnits.KgToLb(WeightUnits.LbToKg(225)), 6));
    }

    [Theory]
    [InlineData(200, 1, 200)]
    [InlineData(150, 5, 175)]
    [InlineData(90, 10, 120)]
    public void Estimates_one_rep_max(int kg, int reps, int expected) =>
        Assert.Equal(expected, Math.Round(OneRepMax.Estimate(kg, reps), 6));

    [Theory]
    [InlineData(100, 0)]
    [InlineData(100, 11)]
    [InlineData(0, 5)]
    [InlineData(-20, 5)]
    public void Rejects_sets_it_cannot_estimate(int kg, int reps) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OneRepMax.Estimate(kg, reps));

    [Theory]
    [InlineData(Strategy.Conservative, 175, 185, 195)]
    [InlineData(Strategy.Standard, 180, 192.5, 200)]
    [InlineData(Strategy.Aggressive, 185, 195, 205)]
    public void Plans_a_200_kg_lifter(Strategy strategy, double first, double second, double third) =>
        Assert.Equal(new AttemptPlan((decimal)first, (decimal)second, (decimal)third), AttemptPlanner.Plan(200, strategy));

    [Fact]
    public void Every_plan_is_legal_across_the_whole_range()
    {
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            for (var max = MeetRules.MinimumKg; max <= 500; max += 0.5m)
            {
                var plan = AttemptPlanner.Plan(max, strategy);
                Assert.True(MeetRules.IsLoadable(plan.OpenerKg), $"{strategy} {max}: {plan}");
                Assert.True(MeetRules.IsLegalNext(plan.OpenerKg, true, plan.SecondKg), $"{strategy} {max}: {plan}");
                Assert.True(MeetRules.IsLegalNext(plan.SecondKg, true, plan.ThirdKg), $"{strategy} {max}: {plan}");
            }
        }
    }

    [Theory]
    [InlineData(180, true, 180, false)]
    [InlineData(180, true, 182.5, true)]
    [InlineData(180, false, 180, true)]
    [InlineData(180, false, 177.5, false)]
    [InlineData(180, true, 183, false)]
    public void Enforces_the_next_attempt_rule(double previous, bool good, double next, bool legal) =>
        Assert.Equal(legal, MeetRules.IsLegalNext((decimal)previous, good, (decimal)next));

    [Fact]
    public void Follows_the_plan_after_a_good_lift_and_repeats_after_a_miss()
    {
        Assert.Equal(192.5m, AttemptPlanner.SuggestNext(180, true, 192.5m));
        Assert.Equal(180m, AttemptPlanner.SuggestNext(180, false, 192.5m));
    }

    [Fact]
    public void Suggests_a_legal_weight_when_the_lifter_went_past_the_plan() =>
        Assert.Equal(197.5m, AttemptPlanner.SuggestNext(195, true, 192.5m));
}

namespace MeetPlanner.Api.Data;

public enum Lift { Squat, Bench, Deadlift }
public enum WeightUnit { Kg, Lb }
public enum AttemptResult { Pending, Good, Miss }

public class TrainingSet : IOwned
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public Lift Lift { get; set; }
    public DateOnly PerformedOn { get; set; }
    public decimal WeightKg { get; set; }

    /// <summary>The unit the lifter typed, so the app can show the set back the same way.</summary>
    public WeightUnit EnteredUnit { get; set; }
    public int Reps { get; set; }
    public string? Notes { get; set; }
}

public class Meet : IOwned
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public required string Name { get; set; }
    public DateOnly Date { get; set; }
    public List<Attempt> Attempts { get; set; } = [];
}

public class Attempt
{
    public int Id { get; set; }
    public int MeetId { get; set; }
    public Lift Lift { get; set; }
    public int Number { get; set; }
    public decimal PlannedKg { get; set; }
    public decimal? ActualKg { get; set; }
    public AttemptResult Result { get; set; }
}

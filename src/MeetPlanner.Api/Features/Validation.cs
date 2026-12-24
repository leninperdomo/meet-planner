namespace MeetPlanner.Api.Features;

public sealed class Errors
{
    private readonly Dictionary<string, string[]> _errors = [];

    public Errors Require(bool condition, string field, string message)
    {
        if (!condition) _errors.TryAdd(field, [message]);
        return this;
    }

    public bool Any => _errors.Count > 0;

    public IResult ToResult() => Results.ValidationProblem(_errors);
}

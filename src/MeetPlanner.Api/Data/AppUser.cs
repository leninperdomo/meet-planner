using Microsoft.AspNetCore.Identity;

namespace MeetPlanner.Api.Data;

public class AppUser : IdentityUser
{
    public bool IsDemo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Data that belongs to one account. PlannerDb hides it from everyone else.</summary>
public interface IOwned
{
    string UserId { get; set; }
}

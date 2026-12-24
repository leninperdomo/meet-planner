using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using MeetPlanner.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MeetPlanner.Api.Features;

public record Credentials(string? Email, string? Password);

/// <summary>Email is null for a demo account.</summary>
public record AccountResponse(string? Email, bool IsDemo);

public static class Accounts
{
    private const int MinPasswordLength = 10;
    private const int MaxPasswordLength = 128;
    private const string RateLimit = "accounts";
    private static readonly TimeSpan DemoLifetime = TimeSpan.FromHours(24);

    public static void AddAccounts(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddIdentityCore<AppUser>(options =>
            {
                // Length matters more than forced symbols (NIST SP 800-63B).
                options.Password = new PasswordOptions
                {
                    RequiredLength = MinPasswordLength, RequireDigit = false, RequireLowercase = false,
                    RequireUppercase = false, RequireNonAlphanumeric = false,
                };
                options.User.AllowedUserNameCharacters = "";
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<PlannerDb>()
            .AddSignInManager();
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        // Check the account on every request, so a deleted one is signed out at once.
        builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "meet-planner";
            options.Cookie.HttpOnly = true;
            // Browsers will not send the cookie on requests from other sites, which blocks CSRF.
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    /// <summary>One IPv6 customer controls a whole /64 block, so that block counts as one address.</summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null) return "";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }

    public static void MapAccounts(this IEndpointRouteBuilder api)
    {
        var account = api.MapGroup("/account");

        account.MapGet("", async (HttpContext http, UserManager<AppUser> users) =>
            await users.GetUserAsync(http.User) is { } user ? Results.Ok(ToResponse(user)) : Results.Unauthorized())
            .RequireAuthorization();

        account.MapDelete("", async (HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
        {
            // The database deletes the account's sets and meets along with it.
            if (await users.GetUserAsync(http.User) is { } user) await users.DeleteAsync(user);
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        account.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        });

        account.MapPost("/register", Register).RequireRateLimiting(RateLimit);
        account.MapPost("/login", Login).RequireRateLimiting(RateLimit);
        account.MapPost("/demo", StartDemo).RequireRateLimiting(RateLimit);
    }

    private static async Task<IResult> Register(Credentials request, UserManager<AppUser> users, SignInManager<AppUser> signIn, TimeProvider clock)
    {
        var email = request.Email?.Trim() ?? "";
        var password = request.Password ?? "";
        var errors = new Errors()
            .Require(email.Length <= 254 && new EmailAddressAttribute().IsValid(email) && email != "", "email", "Enter a valid email address.")
            .Require(password.Length is >= MinPasswordLength and <= MaxPasswordLength, "password",
                $"Use a password of {MinPasswordLength} to {MaxPasswordLength} characters.");
        if (errors.Any) return errors.ToResult();

        var user = new AppUser { UserName = email, Email = email, CreatedAt = clock.GetUtcNow() };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var taken = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
            return errors.Require(false, "email", taken ? "That email already has an account. Sign in instead." : result.Errors.First().Description).ToResult();
        }
        await signIn.SignInAsync(user, isPersistent: true);
        return Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> Login(Credentials request, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var email = request.Email?.Trim() ?? "";
        var password = request.Password ?? "";
        var result = password.Length > MaxPasswordLength ? SignInResult.Failed
            : await signIn.PasswordSignInAsync(email, password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return Results.Problem("Too many wrong passwords. Try again in 5 minutes.", statusCode: StatusCodes.Status429TooManyRequests);
        if (!result.Succeeded)
            return Results.Problem("That email and password do not match an account.", statusCode: StatusCodes.Status400BadRequest);
        return Results.Ok(ToResponse((await users.FindByNameAsync(email))!));
    }

    /// <summary>Gives each visitor a private copy of the sample data, and clears out expired copies.</summary>
    private static async Task<IResult> StartDemo(PlannerDb db, UserManager<AppUser> users, SignInManager<AppUser> signIn, TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        var expired = now - DemoLifetime;
        await db.Users.Where(u => u.IsDemo && u.CreatedAt < expired).ExecuteDeleteAsync();

        var user = new AppUser { UserName = $"demo-{Guid.NewGuid():N}", IsDemo = true, CreatedAt = now };
        DemoData.AddTo(db, user.Id, DateOnly.FromDateTime(now.UtcDateTime));
        // Saves the account and its sample data together.
        var result = await users.CreateAsync(user);
        if (!result.Succeeded) throw new InvalidOperationException(result.Errors.First().Description);

        await signIn.SignInAsync(user, isPersistent: false);
        return Results.Ok(ToResponse(user));
    }

    private static AccountResponse ToResponse(AppUser user) => new(user.Email, user.IsDemo);
}

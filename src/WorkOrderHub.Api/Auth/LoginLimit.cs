using System.Threading.RateLimiting;

namespace WorkOrderHub.Api.Auth;

// Each internet address may try to log in 10 times a minute. After that it gets a 429 until the minute is over.
public static class LoginLimit
{
    public const string Policy = "login";
    public const int TriesPerMinute = 10;

    public static IServiceCollection AddLoginLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;   // the default is 503
            options.AddPolicy(Policy, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                // One counter per address, so one attacker does not lock out everybody else.
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = TriesPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
        });
}

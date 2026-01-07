using ShivrajNaikTest.Services;
using System.Net;

namespace ShivrajNaikTest.Middleware;

public class RateLimitMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitMiddleware> _logger;

    public RateLimitMiddleware(RequestDelegate next, ILogger<RateLimitMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IRateLimitService rateLimitService)
    {
        var identifier = GetClientIdentifier(context);

        var result = await rateLimitService.CheckRateLimitAsync(identifier);

        context.Response.Headers["X-RateLimit-Limit"] = result.Limit.ToString();
        context.Response.Headers["X-RateLimit-Remaining"] = result.RemainingRequests.ToString();

        if (!result.IsAllowed)
        {
            context.Response.Headers["X-RateLimit-Retry-After"] = result.RetryAfter.TotalSeconds.ToString("F0");
            context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
            
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Rate limit exceeded",
                retryAfter = $"{result.RetryAfter.TotalSeconds:F0} seconds"
            });

            return;
        }

        await _next(context);
    }

    private string GetClientIdentifier(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("X-Client-Id", out var clientId) 
            && !string.IsNullOrEmpty(clientId))
        {
            return clientId.ToString();
        }

        var ipAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return ipAddress;
    }
}

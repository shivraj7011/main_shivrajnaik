using ShivrajNaikTest.Models;

namespace ShivrajNaikTest.Services;

public interface IRateLimitService
{
    Task<RateLimitResult> CheckRateLimitAsync(string identifier);
}

public class RateLimitResult
{
    public bool IsAllowed { get; set; }
    public int RemainingRequests { get; set; }
    public TimeSpan RetryAfter { get; set; }
    public int Limit { get; set; }
}

namespace ShivrajNaikTest.Configuration;

public class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    public int DefaultRequestLimit { get; set; } = 100;
    public int DefaultTimeWindowSeconds { get; set; } = 60;
    public Dictionary<string, UserRateLimit> UserSpecificLimits { get; set; } = new();
}

public class UserRateLimit
{
    public int RequestLimit { get; set; }
    public int TimeWindowSeconds { get; set; }
}

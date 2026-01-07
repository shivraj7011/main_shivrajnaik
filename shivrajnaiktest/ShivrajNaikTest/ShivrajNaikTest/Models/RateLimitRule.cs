namespace ShivrajNaikTest.Models;

public class RateLimitRule
{
    public int RequestLimit { get; set; }
    public TimeSpan TimeWindow { get; set; }
    public string? UserIdentifier { get; set; }

    public RateLimitRule(int requestLimit, TimeSpan timeWindow, string? userIdentifier = null)
    {
        RequestLimit = requestLimit;
        TimeWindow = timeWindow;
        UserIdentifier = userIdentifier;
    }
}

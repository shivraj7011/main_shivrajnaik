using Microsoft.Extensions.Options;
using ShivrajNaikTest.Configuration;
using ShivrajNaikTest.Models;

namespace ShivrajNaikTest.Services;

public class RateLimitService : IRateLimitService
{
    private readonly IRateLimitStore _store;
    private readonly ILogger<RateLimitService> _logger;
    private readonly RateLimitOptions _options;

    public RateLimitService(
        IRateLimitStore store,
        IOptions<RateLimitOptions> options,
        ILogger<RateLimitService> logger)
    {
        _store = store;
        _options = options.Value;
        _logger = logger;
    }

    public Task<RateLimitResult> CheckRateLimitAsync(string identifier)
    {
        var rule = GetRuleForIdentifier(identifier);
        var currentCount = _store.GetRequestCount(identifier, rule.TimeWindow);

        if (currentCount >= rule.RequestLimit)
        {
            _logger.LogWarning(
                "Rate limit exceeded for {Identifier}. Count: {Count}, Limit: {Limit}",
                identifier, currentCount, rule.RequestLimit);

            return Task.FromResult(new RateLimitResult
            {
                IsAllowed = false,
                RemainingRequests = 0,
                RetryAfter = rule.TimeWindow,
                Limit = rule.RequestLimit
            });
        }

        _store.RecordRequest(identifier, DateTime.UtcNow);
        _store.CleanupOldEntries(identifier, DateTime.UtcNow - rule.TimeWindow);

        _logger.LogDebug(
            "Request allowed for {Identifier}. Count: {Count}/{Limit}",
            identifier, currentCount + 1, rule.RequestLimit);

        return Task.FromResult(new RateLimitResult
        {
            IsAllowed = true,
            RemainingRequests = rule.RequestLimit - currentCount - 1,
            RetryAfter = TimeSpan.Zero,
            Limit = rule.RequestLimit
        });
    }

    private RateLimitRule GetRuleForIdentifier(string identifier)
    {
        if (_options.UserSpecificLimits.TryGetValue(identifier, out var userLimit))
        {
            return new RateLimitRule(
                userLimit.RequestLimit,
                TimeSpan.FromSeconds(userLimit.TimeWindowSeconds),
                identifier);
        }

        return new RateLimitRule(
            _options.DefaultRequestLimit,
            TimeSpan.FromSeconds(_options.DefaultTimeWindowSeconds));
    }
}

namespace ShivrajNaikTest.Services;

public interface IRateLimitStore
{
    void RecordRequest(string identifier, DateTime timestamp);
    int GetRequestCount(string identifier, TimeSpan timeWindow);
    void CleanupOldEntries(string identifier, DateTime cutoffTime);
}

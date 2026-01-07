using System.Collections.Concurrent;

namespace ShivrajNaikTest.Services;

public class InMemoryRateLimitStore : IRateLimitStore
{
    private readonly ConcurrentDictionary<string, List<DateTime>> _requestLog = new();
    private readonly SemaphoreSlim _cleanupLock = new(1, 1);

    public void RecordRequest(string identifier, DateTime timestamp)
    {
        _requestLog.AddOrUpdate(
            identifier,
            _ => new List<DateTime> { timestamp },
            (_, list) =>
            {
                lock (list)
                {
                    list.Add(timestamp);
                }
                return list;
            });
    }

    public int GetRequestCount(string identifier, TimeSpan timeWindow)
    {
        if (!_requestLog.TryGetValue(identifier, out var timestamps))
        {
            return 0;
        }

        var cutoffTime = DateTime.UtcNow - timeWindow;
        
        lock (timestamps)
        {
            return timestamps.Count(t => t >= cutoffTime);
        }
    }

    public void CleanupOldEntries(string identifier, DateTime cutoffTime)
    {
        if (!_requestLog.TryGetValue(identifier, out var timestamps))
        {
            return;
        }

        lock (timestamps)
        {
            timestamps.RemoveAll(t => t < cutoffTime);
        }
    }
}

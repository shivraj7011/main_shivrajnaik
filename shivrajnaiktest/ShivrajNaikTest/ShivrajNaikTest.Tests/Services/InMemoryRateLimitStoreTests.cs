using ShivrajNaikTest.Services;
using Xunit;

namespace ShivrajNaikTest.Tests.Services;

public class InMemoryRateLimitStoreTests
{
    [Fact]
    public void RecordRequest_ShouldIncrementCount()
    {
        var store = new InMemoryRateLimitStore();
        var identifier = "test-user";
        var timestamp = DateTime.UtcNow;

        store.RecordRequest(identifier, timestamp);
        var count = store.GetRequestCount(identifier, TimeSpan.FromMinutes(1));

        Assert.Equal(1, count);
    }

    [Fact]
    public void GetRequestCount_ShouldOnlyCountRequestsWithinTimeWindow()
    {
        var store = new InMemoryRateLimitStore();
        var identifier = "test-user";
        var now = DateTime.UtcNow;

        store.RecordRequest(identifier, now.AddSeconds(-90));
        store.RecordRequest(identifier, now.AddSeconds(-30));
        store.RecordRequest(identifier, now.AddSeconds(-10));
        store.RecordRequest(identifier, now);

        var count = store.GetRequestCount(identifier, TimeSpan.FromSeconds(60));

        Assert.Equal(3, count);
    }

    [Fact]
    public void CleanupOldEntries_ShouldRemoveExpiredRequests()
    {
        var store = new InMemoryRateLimitStore();
        var identifier = "test-user";
        var now = DateTime.UtcNow;

        store.RecordRequest(identifier, now.AddSeconds(-90));
        store.RecordRequest(identifier, now.AddSeconds(-30));
        store.RecordRequest(identifier, now);

        store.CleanupOldEntries(identifier, now.AddSeconds(-60));
        var count = store.GetRequestCount(identifier, TimeSpan.FromMinutes(5));

        Assert.Equal(2, count);
    }

    [Fact]
    public void RecordRequest_ShouldHandleConcurrentRequests()
    {
        var store = new InMemoryRateLimitStore();
        var identifier = "test-user";
        var tasks = new List<Task>();

        for (int i = 0; i < 100; i++)
        {
            tasks.Add(Task.Run(() => store.RecordRequest(identifier, DateTime.UtcNow)));
        }

        Task.WaitAll(tasks.ToArray());

        var count = store.GetRequestCount(identifier, TimeSpan.FromMinutes(1));

        Assert.Equal(100, count);
    }

    [Fact]
    public void GetRequestCount_ShouldReturnZeroForUnknownIdentifier()
    {
        var store = new InMemoryRateLimitStore();

        var count = store.GetRequestCount("unknown-user", TimeSpan.FromMinutes(1));

        Assert.Equal(0, count);
    }
}

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using ShivrajNaikTest.Configuration;
using ShivrajNaikTest.Services;
using Xunit;

namespace ShivrajNaikTest.Tests.Services;

public class RateLimitServiceTests
{
    private readonly Mock<IRateLimitStore> _mockStore;
    private readonly Mock<ILogger<RateLimitService>> _mockLogger;
    private readonly RateLimitOptions _options;

    public RateLimitServiceTests()
    {
        _mockStore = new Mock<IRateLimitStore>();
        _mockLogger = new Mock<ILogger<RateLimitService>>();
        _options = new RateLimitOptions
        {
            DefaultRequestLimit = 10,
            DefaultTimeWindowSeconds = 60
        };
    }

    [Fact]
    public async Task CheckRateLimitAsync_ShouldAllowRequest_WhenUnderLimit()
    {
        _mockStore.Setup(s => s.GetRequestCount(It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .Returns(5);

        var service = new RateLimitService(_mockStore.Object, Options.Create(_options), _mockLogger.Object);

        var result = await service.CheckRateLimitAsync("test-user");

        Assert.True(result.IsAllowed);
        Assert.Equal(4, result.RemainingRequests);
        _mockStore.Verify(s => s.RecordRequest(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public async Task CheckRateLimitAsync_ShouldDenyRequest_WhenLimitExceeded()
    {
        _mockStore.Setup(s => s.GetRequestCount(It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .Returns(10);

        var service = new RateLimitService(_mockStore.Object, Options.Create(_options), _mockLogger.Object);

        var result = await service.CheckRateLimitAsync("test-user");

        Assert.False(result.IsAllowed);
        Assert.Equal(0, result.RemainingRequests);
        _mockStore.Verify(s => s.RecordRequest(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task CheckRateLimitAsync_ShouldUseUserSpecificLimit()
    {
        _options.UserSpecificLimits["premium-user"] = new UserRateLimit
        {
            RequestLimit = 100,
            TimeWindowSeconds = 60
        };

        _mockStore.Setup(s => s.GetRequestCount(It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .Returns(50);

        var service = new RateLimitService(_mockStore.Object, Options.Create(_options), _mockLogger.Object);

        var result = await service.CheckRateLimitAsync("premium-user");

        Assert.True(result.IsAllowed);
        Assert.Equal(49, result.RemainingRequests);
        Assert.Equal(100, result.Limit);
    }

    [Fact]
    public async Task CheckRateLimitAsync_ShouldCleanupOldEntries()
    {
        _mockStore.Setup(s => s.GetRequestCount(It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .Returns(5);

        var service = new RateLimitService(_mockStore.Object, Options.Create(_options), _mockLogger.Object);

        await service.CheckRateLimitAsync("test-user");

        _mockStore.Verify(s => s.CleanupOldEntries(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Once);
    }
}

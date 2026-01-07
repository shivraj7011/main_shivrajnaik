using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using Xunit;

namespace ShivrajNaikTest.Tests.Integration;

public class RateLimitIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public RateLimitIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RateLimitMiddleware_ShouldAllowRequestsUnderLimit()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Id", "test-user-" + Guid.NewGuid());

        var response = await client.GetAsync("/api/RateLimitTest/test");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-RateLimit-Limit"));
        Assert.True(response.Headers.Contains("X-RateLimit-Remaining"));
    }

    [Fact]
    public async Task RateLimitMiddleware_ShouldBlockRequestsOverLimit()
    {
        var client = _factory.CreateClient();
        var clientId = "test-user-" + Guid.NewGuid();
        client.DefaultRequestHeaders.Add("X-Client-Id", clientId);

        var responses = new List<HttpResponseMessage>();
        for (int i = 0; i < 15; i++)
        {
            responses.Add(await client.GetAsync("/api/RateLimitTest/test"));
        }

        var successCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var blockedCount = responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests);

        Assert.True(successCount <= 10, $"Expected at most 10 successful requests, got {successCount}");
        Assert.True(blockedCount >= 5, $"Expected at least 5 blocked requests, got {blockedCount}");

        var lastResponse = responses.Last();
        if (lastResponse.StatusCode == HttpStatusCode.TooManyRequests)
        {
            Assert.True(lastResponse.Headers.Contains("X-RateLimit-Retry-After"));
        }
    }
}

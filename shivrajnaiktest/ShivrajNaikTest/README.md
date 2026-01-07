# Rate Limiting Service

A robust, production-ready rate limiting service built with ASP.NET Core (.NET 10) that provides configurable request throttling with support for both global and user-specific limits.

## Project Overview

This service implements a **Sliding Window Log** rate limiting algorithm to accurately track and limit API requests. The solution features:

- Configurable rate limits without code changes or restarts
- User-specific and global rate limiting rules
- In-memory storage with swappable architecture for distributed scenarios
- Comprehensive automated testing
- RESTful API with rate limit headers
- Detailed logging and observability
- Docker support for containerized deployment

## Setup and Execution

### Prerequisites
- .NET 10 SDK
- Docker (optional, for containerized deployment)

### Local Development Setup

1. **Clone the repository**
   ```bash
   git clone <repository-url>
   cd ShivrajNaikTest
   ```

2. **Restore dependencies**
   ```bash
   dotnet restore
   ```

3. **Configure rate limits** (optional)

   Edit `appsettings.json` or `appsettings.Development.json`:
   ```json
   {
     "RateLimit": {
       "DefaultRequestLimit": 100,
       "DefaultTimeWindowSeconds": 60,
       "UserSpecificLimits": {
         "premium-user": {
           "RequestLimit": 1000,
           "TimeWindowSeconds": 60
         }
       }
     }
   }
   ```

4. **Run the service**
   ```bash
   dotnet run --project ShivrajNaikTest
   ```

   The service will be available at:
   - HTTP: `http://localhost:5192`
   - HTTPS: `https://localhost:7037`

### Running Tests

```bash
# Run all tests
dotnet test

# Run with detailed output
dotnet test --verbosity detailed

# Run with coverage (requires additional package)
dotnet test --collect:"XPlat Code Coverage"
```

### Docker Deployment

1. **Build the Docker image**
   ```bash
   docker build -t rate-limit-service .
   ```

2. **Run the container**
   ```bash
   docker run -d -p 8080:8080 -p 8081:8081 rate-limit-service
   ```

3. **With custom configuration**
   ```bash
   docker run -d -p 8080:8080 \
     -e RateLimit__DefaultRequestLimit=200 \
     -e RateLimit__DefaultTimeWindowSeconds=60 \
     rate-limit-service
   ```

## API Documentation

### Test Endpoint

#### GET /api/RateLimitTest/test

Simple endpoint to test rate limiting functionality.

**Request:**
```bash
curl -X GET http://localhost:5192/api/RateLimitTest/test \
  -H "X-Client-Id: my-user-id"
```

**Response (Success - 200 OK):**
```json
{
  "message": "Request successful",
  "timestamp": "2026-01-07T10:30:00Z"
}
```

**Response Headers:**
```
X-RateLimit-Limit: 100
X-RateLimit-Remaining: 95
```

**Response (Rate Limited - 429 Too Many Requests):**
```json
{
  "error": "Rate limit exceeded",
  "retryAfter": "45 seconds"
}
```

**Response Headers:**
```
X-RateLimit-Limit: 100
X-RateLimit-Remaining: 0
X-RateLimit-Retry-After: 45
```

#### POST /api/RateLimitTest/test

Test endpoint for POST requests.

**Request:**
```bash
curl -X POST http://localhost:5192/api/RateLimitTest/test \
  -H "Content-Type: application/json" \
  -H "X-Client-Id: my-user-id" \
  -d '{"test": "data"}'
```

### Client Identification

The service identifies clients in the following priority order:

1. **X-Client-Id header** - Use this for user-specific limits
2. **IP Address** - Fallback for anonymous clients

**Example with user-specific limit:**
```bash
curl -H "X-Client-Id: premium-user" http://localhost:5192/api/RateLimitTest/test
```

## Design Decisions & Trade-offs

### Rate Limiting Algorithm: Sliding Window Log

**Choice:** I implemented the **Sliding Window Log** algorithm.

**Rationale:**
- **Accuracy:** Unlike Fixed Window Counter, this algorithm doesn't suffer from boundary issues where users can make 2x requests by splitting across window boundaries
- **Precision:** Provides exact request counting within any time window
- **Fairness:** Ensures consistent enforcement regardless of when the window is queried
- **Memory Trade-off:** While it requires storing individual timestamps (more memory than counters), this is acceptable for the in-memory requirement and provides better accuracy

**Alternative Considerations:**
- **Token Bucket:** Better for burst handling but more complex to understand and tune
- **Fixed Window Counter:** Simpler but has boundary exploitation issues
- **Sliding Window Counter:** Good compromise but less accurate than log-based approach

### Code Architecture

#### Layered Architecture with Dependency Inversion

```
???????????????????????????????????????
?     Middleware Layer                ?
?  (RateLimitMiddleware)              ?
???????????????????????????????????????
               ?
???????????????????????????????????????
?     Service Layer                   ?
?  (IRateLimitService)                ?
???????????????????????????????????????
               ?
???????????????????????????????????????
?     Storage Abstraction             ?
?  (IRateLimitStore)                  ?
???????????????????????????????????????
               ?
    ???????????????????????
    ?                     ?
?????????????    ????????????????????
? InMemory  ?    ? Redis (Future)   ?
?   Store   ?    ?  Implementation  ?
?????????????    ????????????????????
```

**Key Design Principles:**

1. **Interface Segregation:** `IRateLimitStore` provides a clean contract for storage operations
2. **Open/Closed Principle:** Can add new storage implementations without modifying existing code
3. **Single Responsibility:** Each class has one clear purpose
4. **Dependency Injection:** All dependencies injected via constructor for testability

**Benefits:**
- Easy to test with mocks
- Storage layer can be swapped without touching business logic
- Clear separation of concerns

### In-Memory Store Replacement Strategy

The `IRateLimitStore` interface abstracts all storage operations:

```csharp
public interface IRateLimitStore
{
    void RecordRequest(string identifier, DateTime timestamp);
    int GetRequestCount(string identifier, TimeSpan timeWindow);
    void CleanupOldEntries(string identifier, DateTime cutoffTime);
}
```

**To swap for Redis/Memcached:**

1. Create new implementation:
```csharp
public class RedisRateLimitStore : IRateLimitStore
{
    private readonly IConnectionMultiplexer _redis;
    
    public void RecordRequest(string identifier, DateTime timestamp)
    {
        var db = _redis.GetDatabase();
        db.SortedSetAdd(identifier, timestamp.Ticks, timestamp.Ticks);
    }
    
    public int GetRequestCount(string identifier, TimeSpan timeWindow)
    {
        var db = _redis.GetDatabase();
        var cutoff = DateTime.UtcNow.Add(-timeWindow).Ticks;
        return (int)db.SortedSetLength(identifier, cutoff, double.PositiveInfinity);
    }
    
    // ... implement CleanupOldEntries
}
```

2. Update `Program.cs`:
```csharp
builder.Services.AddSingleton<IRateLimitStore, RedisRateLimitStore>();
```

**No other code changes required!**

### Configuration Design

**Approach:** Hot-reloadable configuration using ASP.NET Core's Options pattern

**Benefits:**
- Changes in `appsettings.json` take effect without restart (in some scenarios)
- Type-safe configuration access
- Environment-specific overrides (Development vs Production)
- Can be overridden via environment variables for Docker/Kubernetes

**Trade-off:** Slightly more verbose than direct configuration access, but significantly more maintainable.

### Concurrency Handling

**In-Memory Store Concurrency:**
- `ConcurrentDictionary` for thread-safe dictionary operations
- `lock` statements for list modifications within each user's request log
- `SemaphoreSlim` for cleanup operations

**Trade-off:** Fine-grained locking provides better concurrency than coarse-grained locking but requires careful implementation to avoid deadlocks.

### Performance vs Accuracy

**Choice:** Prioritized accuracy over raw performance

**Impact:**
- Each request requires O(n) filtering operation where n = requests in window
- Cleanup operation prevents unbounded memory growth
- For typical use cases (100s of requests per minute), performance is excellent

**Mitigation for High-Scale:**
- Switch to Redis with sorted sets (O(log n) operations)
- Implement Sliding Window Counter for O(1) approximate counting
- Add caching layer for repeated checks

### Testing Strategy

**Three-Layer Approach:**

1. **Unit Tests:** Test individual components in isolation (services, stores)
2. **Integration Tests:** Test middleware with real HTTP requests
3. **Concurrency Tests:** Verify thread-safety under parallel load

**Coverage Focus:**
- Core rate limiting logic
- Boundary conditions (exactly at limit)
- Time window edge cases
- Concurrent request handling
- Configuration variations

## Distributed Systems Adaptation

### Challenge

In a distributed environment with multiple service instances behind a load balancer, the in-memory store becomes problematic:

**Problems:**
- Each instance maintains separate counters
- User could make N   limit requests (N = number of instances)
- No shared state between instances

### Solution Architecture

#### 1. Centralized Storage (Recommended)

**Implementation with Redis:**

```
???????????    ???????????    ???????????
?Instance1?    ?Instance2?    ?Instance3?
?  :8080  ?    ?  :8080  ?    ?  :8080  ?
???????????    ???????????    ???????????
     ?              ?              ?
     ???????????????????????????????
                    ?
            ??????????????????
            ?  Redis Cluster ?
            ?  (Shared State)?
            ??????????????????
```

**Benefits:**
- Single source of truth
- Consistent rate limiting across all instances
- Redis sorted sets provide O(log n) performance
- Built-in expiration with TTL

**Implementation:**
```csharp
public class RedisRateLimitStore : IRateLimitStore
{
    public void RecordRequest(string identifier, DateTime timestamp)
    {
        var key = $"ratelimit:{identifier}";
        _redis.SortedSetAdd(key, timestamp.Ticks, timestamp.Ticks);
        _redis.KeyExpire(key, _timeWindow);
    }
    
    public int GetRequestCount(string identifier, TimeSpan timeWindow)
    {
        var key = $"ratelimit:{identifier}";
        var cutoff = DateTime.UtcNow.Add(-timeWindow).Ticks;
        return (int)_redis.SortedSetLength(key, cutoff, double.PositiveInfinity);
    }
}
```

#### 2. Atomic Operations

**Challenge:** Race conditions between check and increment

**Solution:** Use Lua scripts in Redis for atomic operations:

```lua
local key = KEYS[1]
local limit = tonumber(ARGV[1])
local window = tonumber(ARGV[2])
local now = tonumber(ARGV[3])

local cutoff = now - window
redis.call('ZREMRANGEBYSCORE', key, 0, cutoff)

local count = redis.call('ZCARD', key)
if count < limit then
    redis.call('ZADD', key, now, now)
    redis.call('EXPIRE', key, window)
    return {1, limit - count - 1}
else
    return {0, 0}
end
```

#### 3. High Availability

**Setup:**
- Redis Sentinel for automatic failover
- Redis Cluster for horizontal scaling
- Fallback to allow-all mode if Redis unavailable (configurable)

**Trade-offs:**
- **Consistency vs Availability:** During network partitions, choose to fail open (allow requests) or fail closed (deny requests)
- **Latency:** Network call to Redis adds ~1-5ms per request
- **Complexity:** Additional infrastructure to maintain

#### 4. Alternative: Rate Limit at Load Balancer

Modern load balancers (NGINX, HAProxy, AWS ALB) support rate limiting:

**Pros:**
- Centralized enforcement point
- Protects all backend instances
- Lower latency than distributed storage

**Cons:**
- Less flexible than application-level control
- Harder to implement user-specific limits
- May not fit all use cases

### Monitoring in Distributed Systems

**Essential Metrics:**
- Total requests allowed/rejected per instance
- Redis latency and error rate
- Rate limit hit rate by user
- Cache hit/miss ratios

**Implementation:**
```csharp
_logger.LogInformation(
    "RateLimit - User: {User}, Allowed: {Allowed}, Remaining: {Remaining}, Instance: {Instance}",
    identifier, result.IsAllowed, result.RemainingRequests, Environment.MachineName);
```

## Observability

### Logging

The service includes structured logging at key decision points:

**Information Level:**
- Successful request processing
- Rate limit exceeded events
- Configuration changes

**Debug Level:**
- Request count details
- Time window calculations
- Cleanup operations

**Example Log Output:**
```
[Information] Request allowed for 192.168.1.100. Count: 45/100
[Warning] Rate limit exceeded for premium-user. Count: 1000, Limit: 1000
```

### Metrics (Headers)

Every response includes rate limit information:

- `X-RateLimit-Limit`: Maximum requests allowed
- `X-RateLimit-Remaining`: Requests remaining in current window
- `X-RateLimit-Retry-After`: Seconds until limit resets (when blocked)

### Future Enhancements for Observability

**Prometheus Metrics:**
```csharp
private static readonly Counter RequestsTotal = 
    Metrics.CreateCounter("ratelimit_requests_total", "Total requests");
    
private static readonly Counter RequestsBlocked = 
    Metrics.CreateCounter("ratelimit_requests_blocked", "Blocked requests");
    
private static readonly Histogram RequestDuration = 
    Metrics.CreateHistogram("ratelimit_duration_seconds", "Request duration");
```

**Application Insights Integration:**
```csharp
telemetryClient.TrackMetric("RateLimit.Allowed", 1);
telemetryClient.TrackMetric("RateLimit.Denied", 1);
```

## What Would I Improve with More Time

### 1. Adaptive Rate Limiting
Implement dynamic limit adjustment based on system load:
- Reduce limits during high traffic
- Increase limits during off-peak hours
- Per-endpoint limits

### 2. Token Bucket for Burst Handling
Add configurable burst allowance:
```json
{
  "RequestLimit": 100,
  "TimeWindowSeconds": 60,
  "BurstSize": 20
}
```

### 3. Persistent Storage Layer
Add database persistence for analytics:
- Track rate limit violations over time
- Identify abusive users
- Generate usage reports

### 4. Admin API
Create endpoints to manage rate limits:
```
POST /api/admin/ratelimit/users/{userId}/limit
GET  /api/admin/ratelimit/stats
DELETE /api/admin/ratelimit/users/{userId}/reset
```

### 5. Circuit Breaker
Protect against storage failures:
```csharp
var policy = Policy
    .Handle<RedisException>()
    .CircuitBreakerAsync(5, TimeSpan.FromMinutes(1));
```

### 6. Whitelisting/Blacklisting
Add configuration for:
- IP whitelist (no limits)
- IP blacklist (always deny)
- Bypass header for internal services

### 7. More Granular Rules
Support complex rule combinations:
```json
{
  "Rules": [
    {
      "Path": "/api/expensive-operation",
      "Method": "POST",
      "Limit": 10
    },
    {
      "Path": "/api/*",
      "Limit": 100
    }
  ]
}
```

### 8. Better Distributed Locking
Implement distributed locking with Redis:
```csharp
await using var redLock = await _redLockFactory.CreateLockAsync(
    resource: $"ratelimit:{identifier}",
    expiryTime: TimeSpan.FromSeconds(5));
```

### 9. Performance Optimizations
- Implement Sliding Window Counter for O(1) operations
- Add in-memory caching layer with short TTL
- Batch cleanup operations

### 10. Enhanced Testing
- Load testing with JMeter or k6
- Chaos engineering tests (simulate Redis failures)
- Performance benchmarking suite
- Property-based testing with FsCheck



## License

This project is provided as-is for evaluation purposes.

## Contact

For questions about implementation decisions or architecture, please reach out through the hiring process.

---

## Development Notes

This project was developed as a comprehensive demonstration of rate limiting implementation using ASP.NET Core best practices, SOLID principles, and modern software engineering patterns. The architecture emphasizes clean code, testability, and extensibility to support future enhancements such as distributed caching and advanced rate limiting strategies.

**Developed by:** Shivraj Naik


using Microsoft.AspNetCore.Mvc;

namespace ShivrajNaikTest.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RateLimitTestController : ControllerBase
{
    private readonly ILogger<RateLimitTestController> _logger;

    public RateLimitTestController(ILogger<RateLimitTestController> logger)
    {
        _logger = logger;
    }

    [HttpGet("test")]
    public IActionResult Test()
    {
        _logger.LogInformation("Test endpoint called successfully");
        return Ok(new
        {
            message = "Request successful",
            timestamp = DateTime.UtcNow
        });
    }

    [HttpPost("test")]
    public IActionResult TestPost([FromBody] object? data)
    {
        _logger.LogInformation("Test POST endpoint called successfully");
        return Ok(new
        {
            message = "POST request successful",
            timestamp = DateTime.UtcNow,
            receivedData = data
        });
    }
}

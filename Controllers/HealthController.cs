using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NotificationGateway.Models;

namespace NotificationGateway.Controllers;

/// <summary>
/// Health Check Controller with detailed system status
/// </summary>
[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public class HealthController : ControllerBase
{
    private readonly HealthCheckService _healthCheckService;
    private readonly ILogger<HealthController> _logger;

    public HealthController(HealthCheckService healthCheckService, ILogger<HealthController> logger)
    {
        _healthCheckService = healthCheckService;
        _logger = logger;
    }

    /// <summary>
    /// Simple health check - returns 200 if service is running
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetHealth()
    {
        var healthReport = await _healthCheckService.CheckHealthAsync();

        var response = new ApiResponse<object>
        {
            Success = healthReport.Status == HealthStatus.Healthy,
            Message = $"Service is {healthReport.Status}",
            Data = new
            {
                status = healthReport.Status.ToString().ToLower(),
                timestamp = DateTime.UtcNow,
                checks = healthReport.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString().ToLower(),
                    description = e.Value.Description,
                    duration = e.Value.Duration.TotalMilliseconds
                })
            }
        };

        return healthReport.Status == HealthStatus.Healthy
            ? Ok(response)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    /// <summary>
    /// Liveness probe - checks if application is alive
    /// </summary>
    [HttpGet("health/live")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetLiveness()
    {
        return Ok(new { status = "alive", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Readiness probe - checks if application is ready to serve traffic
    /// </summary>
    [HttpGet("health/ready")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetReadiness()
    {
        var healthReport = await _healthCheckService.CheckHealthAsync();

        var isReady = healthReport.Status == HealthStatus.Healthy;

        var response = new ApiResponse<object>
        {
            Success = isReady,
            Message = isReady ? "Service is ready" : "Service is not ready",
            Data = new
            {
                ready = isReady,
                status = healthReport.Status.ToString().ToLower(),
                timestamp = DateTime.UtcNow
            }
        };

        return isReady
            ? Ok(response)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    /// <summary>
    /// Startup probe - checks if application has started successfully
    /// </summary>
    [HttpGet("health/startup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetStartup()
    {
        return Ok(new
        {
            status = "started",
            timestamp = DateTime.UtcNow,
            environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"
        });
    }
}

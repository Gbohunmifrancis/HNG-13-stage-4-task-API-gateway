using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotificationGateway.Models;
using NotificationGateway.Services;
using System.IdentityModel.Tokens.Jwt;

namespace NotificationGateway.Controllers;

/// <summary>
/// Debug controller for testing JWT tokens and Redis (REMOVE IN PRODUCTION)
/// </summary>
[ApiController]
[Route("api/v1/debug")]
[AllowAnonymous] // No auth required for debugging
public class DebugController : ControllerBase
{
    private readonly ILogger<DebugController> _logger;
    private readonly IConfiguration _configuration;
    private readonly ICacheService _cacheService;

    public DebugController(
        ILogger<DebugController> logger, 
        IConfiguration configuration,
        ICacheService cacheService)
    {
        _logger = logger;
        _configuration = configuration;
        _cacheService = cacheService;
    }

    /// <summary>
    /// Test endpoint to decode and inspect JWT token
    /// </summary>
    [HttpPost("decode-token")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public IActionResult DecodeToken([FromBody] TokenRequest request)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            
            if (!handler.CanReadToken(request.Token))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Invalid JWT token format",
                    Error = "invalid_token"
                });
            }

            var jwtToken = handler.ReadJwtToken(request.Token);
            
            var tokenInfo = new
            {
                header = new
                {
                    alg = jwtToken.Header.Alg,
                    typ = jwtToken.Header.Typ
                },
                claims = jwtToken.Claims.Select(c => new { type = c.Type, value = c.Value }).ToList(),
                issued = jwtToken.ValidFrom,
                expires = jwtToken.ValidTo,
                issuer = jwtToken.Issuer,
                audiences = jwtToken.Audiences.ToList(),
                is_expired = jwtToken.ValidTo < DateTime.UtcNow,
                configured_secret = _configuration["Jwt:SecretKey"]?.Substring(0, 8) + "..." // Show first 8 chars
            };

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Token decoded successfully",
                Data = tokenInfo
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error decoding token");
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Message = $"Error decoding token: {ex.Message}",
                Error = "decode_error"
            });
        }
    }

    /// <summary>
    /// Test authenticated endpoint
    /// </summary>
    [HttpGet("test-auth")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public IActionResult TestAuth()
    {
        var claims = User.Claims.Select(c => new { type = c.Type, value = c.Value }).ToList();
        
        return Ok(new ApiResponse<object>
        {
            Success = true,
            Message = "Authentication successful",
            Data = new
            {
                authenticated = User.Identity?.IsAuthenticated ?? false,
                user_id = User.FindFirst("user_id")?.Value,
                claims = claims
            }
        });
    }

    /// <summary>
    /// Test Redis connectivity and operations
    /// </summary>
    [HttpGet("test-redis")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> TestRedis()
    {
        try
        {
            var testKey = "debug:test:connection";
            var testValue = $"Redis test at {DateTime.UtcNow:O}";
            var testData = new { message = testValue, timestamp = DateTime.UtcNow };

            // Test 1: Set a string value
            await _cacheService.SetAsync(testKey, testValue, TimeSpan.FromMinutes(5));
            _logger.LogInformation("✅ Redis SET operation successful");

            // Test 2: Get the string value
            var retrievedValue = await _cacheService.GetStringAsync(testKey);
            var setGetSuccess = retrievedValue == testValue;
            _logger.LogInformation("✅ Redis GET operation successful: {Success}", setGetSuccess);

            // Test 3: Set a complex object
            var objectKey = "debug:test:object";
            await _cacheService.SetAsync(objectKey, testData, TimeSpan.FromMinutes(5));
            _logger.LogInformation("✅ Redis SET (object) operation successful");

            // Test 4: Get the complex object
            var retrievedObject = await _cacheService.GetAsync<object>(objectKey);
            var objectSuccess = retrievedObject != null;
            _logger.LogInformation("✅ Redis GET (object) operation successful: {Success}", objectSuccess);

            // Test 5: Check if key exists
            var exists = await _cacheService.ExistsAsync(testKey);
            _logger.LogInformation("✅ Redis EXISTS operation successful: {Exists}", exists);

            // Test 6: Get TTL
            var ttl = await _cacheService.GetTtlAsync(testKey);
            _logger.LogInformation("✅ Redis TTL operation successful: {TTL} seconds", ttl?.TotalSeconds);

            // Test 7: Remove key
            await _cacheService.RemoveAsync(objectKey);
            var removedExists = await _cacheService.ExistsAsync(objectKey);
            _logger.LogInformation("✅ Redis REMOVE operation successful: {StillExists}", removedExists);

            var redisEnabled = _configuration.GetValue<bool>("Redis:Enabled");
            var redisHost = _configuration["Redis:Host"];

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Redis is working correctly! ✅",
                Data = new
                {
                    redis_enabled = redisEnabled,
                    redis_host = redisHost,
                    cache_service_type = _cacheService.GetType().Name,
                    tests = new
                    {
                        set_string = true,
                        get_string = setGetSuccess,
                        set_object = true,
                        get_object = objectSuccess,
                        exists = exists,
                        ttl_seconds = ttl?.TotalSeconds,
                        remove = !removedExists
                    },
                    test_data = new
                    {
                        key = testKey,
                        value = retrievedValue,
                        ttl_remaining = ttl?.TotalSeconds
                    },
                    timestamp = DateTime.UtcNow
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Redis test failed");
            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Message = $"Redis test failed: {ex.Message}",
                Error = "redis_test_failed",
                Data = new
                {
                    cache_service_type = _cacheService.GetType().Name,
                    redis_enabled = _configuration.GetValue<bool>("Redis:Enabled"),
                    exception = ex.Message,
                    stack_trace = ex.StackTrace
                }
            });
        }
    }
}

public class TokenRequest
{
    public string Token { get; set; } = string.Empty;
}

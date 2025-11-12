using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotificationGateway.Models;
using System.IdentityModel.Tokens.Jwt;

namespace NotificationGateway.Controllers;

/// <summary>
/// Debug controller for testing JWT tokens (REMOVE IN PRODUCTION)
/// </summary>
[ApiController]
[Route("api/v1/debug")]
[AllowAnonymous] // No auth required for debugging
public class DebugController : ControllerBase
{
    private readonly ILogger<DebugController> _logger;
    private readonly IConfiguration _configuration;

    public DebugController(ILogger<DebugController> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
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
}

public class TokenRequest
{
    public string Token { get; set; } = string.Empty;
}

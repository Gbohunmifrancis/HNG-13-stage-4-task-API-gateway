using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace NotificationGateway.Services;

public class ServiceTokenManager : IServiceTokenManager
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<ServiceTokenManager> _logger;
    private string? _cachedToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public ServiceTokenManager(IConfiguration configuration, ILogger<ServiceTokenManager> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string> GetServiceTokenAsync()
    {
        // Check if token is still valid (with 5 min buffer)
        if (!string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _tokenExpiry.AddMinutes(-5))
        {
            return _cachedToken;
        }

        // Need to refresh token
        await _lock.WaitAsync();
        try
        {
            // Double-check after acquiring lock
            if (!string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _tokenExpiry.AddMinutes(-5))
            {
                return _cachedToken;
            }

            await RefreshTokenAsync();
            return _cachedToken!;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task RefreshTokenAsync()
    {
        _logger.LogInformation("Refreshing service token");

        var jwtSettings = _configuration.GetSection("Jwt");
        var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey is not configured");
        
        var serviceAuth = _configuration.GetSection("ServiceAuth");
        var clientId = serviceAuth["ClientId"] ?? "notification_gateway";
        var serviceName = serviceAuth["ServiceName"] ?? "NotificationGateway";

        // Generate a service token
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(secretKey);
        
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, serviceName),
                new Claim("client_id", clientId),
                new Claim("service", "true"),
                new Claim(ClaimTypes.Role, "Service")
            }),
            Expires = DateTime.UtcNow.AddHours(24),
            Issuer = jwtSettings["Issuer"],
            Audience = jwtSettings["Audience"],
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        _cachedToken = tokenHandler.WriteToken(token);
        _tokenExpiry = tokenDescriptor.Expires.Value;

        _logger.LogInformation("Service token refreshed, expires at {Expiry}", _tokenExpiry);
        
        await Task.CompletedTask;
    }
}

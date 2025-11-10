using Microsoft.AspNetCore.Mvc;

namespace NotificationGateway.Controllers;

/// <summary>
/// Proxy controller for User Service authentication endpoints
/// These endpoints forward requests to the User Service via Ocelot
/// </summary>
[ApiController]
[Route("gateway/auth")]
public class AuthProxyController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AuthProxyController> _logger;

    public AuthProxyController(
        IHttpClientFactory httpClientFactory,
        ILogger<AuthProxyController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Login to get access token
    /// </summary>
    /// <param name="request">Login credentials</param>
    /// <returns>Access token and user information</returns>
    [HttpPost("login")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    email = request.Email,
                    password = request.Password
                }),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PostAsync("/v1/auth/login", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("User logged in successfully: {Email}", request.Email);
            }

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login");
            return StatusCode(500, new { success = false, message = "Login failed", error = ex.Message });
        }
    }

    /// <summary>
    /// Register a new user
    /// </summary>
    /// <param name="request">Registration details</param>
    /// <returns>User creation confirmation</returns>
    [HttpPost("register")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    first_name = request.FirstName,
                    last_name = request.LastName,
                    email = request.Email,
                    password = request.Password,
                    phone_number = request.PhoneNumber
                }),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PostAsync("/v1/auth/register", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("User registered successfully: {Email}", request.Email);
            }

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration");
            return StatusCode(500, new { success = false, message = "Registration failed", error = ex.Message });
        }
    }

    /// <summary>
    /// Refresh access token
    /// </summary>
    /// <param name="request">Refresh token</param>
    /// <returns>New access token</returns>
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    refresh_token = request.RefreshToken
                }),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PostAsync("/v1/auth/refresh", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during token refresh");
            return StatusCode(500, new { success = false, message = "Token refresh failed", error = ex.Message });
        }
    }

    #region Request Models

    public class LoginRequest
    {
        /// <summary>
        /// User's email address
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// User's password
        /// </summary>
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        /// <summary>
        /// User's first name
        /// </summary>
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// User's last name
        /// </summary>
        public string LastName { get; set; } = string.Empty;

        /// <summary>
        /// User's email address
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// User's password (minimum 8 characters)
        /// </summary>
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// User's phone number (optional)
        /// </summary>
        public string? PhoneNumber { get; set; }
    }

    public class RefreshTokenRequest
    {
        /// <summary>
        /// Refresh token received during login
        /// </summary>
        public string RefreshToken { get; set; } = string.Empty;
    }

    #endregion
}

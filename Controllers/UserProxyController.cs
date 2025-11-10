using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NotificationGateway.Controllers;

/// <summary>
/// Proxy controller for User Service user management endpoints
/// These endpoints forward requests to the User Service
/// </summary>
[ApiController]
[Route("gateway/users")]
[Authorize]
public class UserProxyController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<UserProxyController> _logger;

    public UserProxyController(
        IHttpClientFactory httpClientFactory,
        ILogger<UserProxyController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Get user profile information
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <returns>User profile details</returns>
    [HttpGet("{userId}")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserProfile(string userId)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            // Forward the Authorization header
            var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader))
            {
                client.DefaultRequestHeaders.Add("Authorization", authHeader);
            }

            var response = await client.GetAsync($"/v1/users/{userId}");
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user profile");
            return StatusCode(500, new { success = false, message = "Failed to get user profile", error = ex.Message });
        }
    }

    /// <summary>
    /// Update user profile information
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="request">Updated profile data</param>
    /// <returns>Update confirmation</returns>
    [HttpPut("{userId}")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateUserProfile(string userId, [FromBody] UpdateProfileRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            // Forward the Authorization header
            var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader))
            {
                client.DefaultRequestHeaders.Add("Authorization", authHeader);
            }

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PutAsync($"/v1/users/{userId}", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user profile");
            return StatusCode(500, new { success = false, message = "Failed to update user profile", error = ex.Message });
        }
    }

    /// <summary>
    /// Get user contact preferences
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <returns>Contact preferences</returns>
    [HttpGet("{userId}/contact")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserContact(string userId)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            // Forward the Authorization header
            var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader))
            {
                client.DefaultRequestHeaders.Add("Authorization", authHeader);
            }

            var response = await client.GetAsync($"/v1/users/{userId}/contact");
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user contact");
            return StatusCode(500, new { success = false, message = "Failed to get user contact", error = ex.Message });
        }
    }

    /// <summary>
    /// Update user contact preferences
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="request">Updated contact preferences</param>
    /// <returns>Update confirmation</returns>
    [HttpPut("{userId}/contact")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateUserContact(string userId, [FromBody] UpdateContactRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            // Forward the Authorization header
            var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader))
            {
                client.DefaultRequestHeaders.Add("Authorization", authHeader);
            }

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PutAsync($"/v1/users/{userId}/contact", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user contact");
            return StatusCode(500, new { success = false, message = "Failed to update user contact", error = ex.Message });
        }
    }

    /// <summary>
    /// Update user push notification token
    /// </summary>
    /// <param name="userId">User ID</param>
    /// <param name="request">Push token</param>
    /// <returns>Update confirmation</returns>
    [HttpPut("{userId}/push_token")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdatePushToken(string userId, [FromBody] UpdatePushTokenRequest request)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("UserServiceDirect");
            
            // Forward the Authorization header
            var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
            if (!string.IsNullOrEmpty(authHeader))
            {
                client.DefaultRequestHeaders.Add("Authorization", authHeader);
            }

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PutAsync($"/v1/users/{userId}/push_token", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            return StatusCode((int)response.StatusCode, 
                System.Text.Json.JsonSerializer.Deserialize<object>(responseContent));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating push token");
            return StatusCode(500, new { success = false, message = "Failed to update push token", error = ex.Message });
        }
    }

    #region Request Models

    public class UpdateProfileRequest
    {
        /// <summary>
        /// User's first name
        /// </summary>
        public string? FirstName { get; set; }

        /// <summary>
        /// User's last name
        /// </summary>
        public string? LastName { get; set; }

        /// <summary>
        /// User's phone number
        /// </summary>
        public string? PhoneNumber { get; set; }
    }

    public class UpdateContactRequest
    {
        /// <summary>
        /// Prefer to receive email notifications
        /// </summary>
        public bool? PrefersEmail { get; set; }

        /// <summary>
        /// Prefer to receive push notifications
        /// </summary>
        public bool? PrefersPush { get; set; }
    }

    public class UpdatePushTokenRequest
    {
        /// <summary>
        /// Push notification token (e.g., Firebase FCM token or Expo push token)
        /// </summary>
        public string PushToken { get; set; } = string.Empty;
    }

    #endregion
}

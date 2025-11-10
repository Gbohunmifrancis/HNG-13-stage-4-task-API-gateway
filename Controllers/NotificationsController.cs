using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotificationGateway.Models;
using NotificationGateway.Contracts;
using NotificationGateway.Services;
using NotificationGateway.Data.Models;
using NotificationGateway.Data.Constants;
using System.Security.Claims;

namespace NotificationGateway.Controllers;

/// <summary>
/// API Gateway controller for handling notification requests
/// Routes messages to appropriate queues (email or push)
/// </summary>
[ApiController]
[Route("api/v1/notifications")]
[Authorize] // Require JWT authentication for all endpoints
public class NotificationsController : ControllerBase
{
    private readonly ILogger<NotificationsController> _logger;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly IIdempotencyService _idempotencyService;
    private readonly INotificationStatusService _statusService;
    private readonly ICircuitBreakerService _circuitBreakerService;

    public NotificationsController(
        ILogger<NotificationsController> logger,
        IPublishEndpoint publishEndpoint,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        IIdempotencyService idempotencyService,
        INotificationStatusService statusService,
        ICircuitBreakerService circuitBreakerService)
    {
        _logger = logger;
        _publishEndpoint = publishEndpoint;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _idempotencyService = idempotencyService;
        _statusService = statusService;
        _circuitBreakerService = circuitBreakerService;
    }

    /// <summary>
    /// Create and queue a new notification request
    /// </summary>
    /// <param name="request">Notification details</param>
    /// <returns>202 Accepted with notification ID and trace ID</returns>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> PostNotification([FromBody] NotificationRequest request)
    {
        // 1. GENERATE TRACE ID (Correlation ID)
        var traceId = HttpContext.TraceIdentifier;

        _logger.LogInformation(
            "Received notification request. TraceId: {TraceId}, UserId: {UserId}, TemplateCode: {TemplateCode}, NotificationType: {NotificationType}, RequestId: {RequestId}",
            traceId, request.UserId, request.TemplateCode, request.NotificationType, request.RequestId);

        try
        {
            // 2. VALIDATE REQUEST
            if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.TemplateCode))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Invalid request: user_id and template_code are required.",
                    Error = "validation_error"
                });
            }

            // 2a. AUTHORIZATION CHECK - Users can only create notifications for themselves
            if (!CanAccessUserResource(request.UserId))
            {
                _logger.LogWarning(
                    "Unauthorized notification creation attempt. AuthenticatedUser: {AuthUser}, RequestedUser: {RequestedUser}",
                    GetAuthenticatedUserId(), request.UserId);
                
                return Forbid();
            }

            // 3. CHECK IDEMPOTENCY
            var (isDuplicate, existingNotificationId) = await _idempotencyService.CheckIdempotencyAsync(request.RequestId);
            
            if (isDuplicate && existingNotificationId.HasValue)
            {
                _logger.LogInformation(
                    "Duplicate request detected. RequestId: {RequestId}, NotificationId: {NotificationId}",
                    request.RequestId, existingNotificationId.Value);

                // Return existing notification
                var existingNotification = await _statusService.GetNotificationAsync(existingNotificationId.Value);
                
                return Accepted(new ApiResponse<object>
                {
                    Success = true,
                    Message = "Notification already processed (duplicate request).",
                    Data = new 
                    { 
                        notification_id = existingNotificationId.Value,
                        trace_id = traceId,
                        status = existingNotification?.Status ?? "unknown",
                        is_duplicate = true
                    }
                });
            }

            // 4. CREATE NOTIFICATION RECORD
            var notificationType = request.NotificationType.ToString().ToLowerInvariant();
            var notificationRecord = await _statusService.CreateNotificationRecordAsync(
                request.UserId,
                request.TemplateCode,
                notificationType,
                request.Variables,
                request.Priority,
                request.Metadata,
                request.RequestId,
                traceId);

            _logger.LogInformation(
                "Created notification record. NotificationId: {NotificationId}, RequestId: {RequestId}",
                notificationRecord.Id, request.RequestId);

            // 5. CALL USER SERVICE (Optional - for enhanced routing)
            // This can be used to validate user exists or get additional user info
            var userPrefs = await GetUserPreferencesAsync(request.UserId, traceId);

            // 6. ROUTE TO APPROPRIATE QUEUE BASED ON NOTIFICATION TYPE
            string queueName;

            switch (request.NotificationType)
            {
                case NotificationType.Email:
                    queueName = "email.queue";
                    break;
                case NotificationType.Push:
                    queueName = "push.queue";
                    break;
                default:
                    queueName = "email.queue"; // fallback
                    break;
            }

            // 7. PUBLISH TO QUEUE
            await PublishToQueueAsync(
                request, 
                traceId, 
                notificationType, 
                queueName,
                notificationRecord.Id);

            _logger.LogInformation(
                "Notification queued successfully. NotificationId: {NotificationId}, NotificationType: {NotificationType}, Queue: {Queue}",
                notificationRecord.Id, notificationType, queueName);

            // 8. RETURN 202 ACCEPTED
            var response = new ApiResponse<object>
            {
                Success = true,
                Message = "Notification request queued successfully.",
                Data = new 
                { 
                    notification_id = notificationRecord.Id,
                    trace_id = traceId,
                    notification_type = notificationType,
                    status = NotificationStatus.Pending
                }
            };

            return Accepted(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error processing notification request. TraceId: {TraceId}, RequestId: {RequestId}",
                traceId, request.RequestId);

            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Message = "An error occurred while processing your request.",
                Error = "internal_server_error"
            });
        }
    }

    /// <summary>
    /// Get user preferences from User Service with circuit breaker protection
    /// </summary>
    private async Task<UserContactDto?> GetUserPreferencesAsync(string userId, string traceId)
    {
        try
        {
            return await _circuitBreakerService.ExecuteAsync(async () =>
            {
                // Use direct client (no service auth) - we'll forward the user's token
                var client = _httpClientFactory.CreateClient("UserServiceDirect");
                
                // Forward the user's Authorization token
                var authHeader = HttpContext.Request.Headers["Authorization"].ToString();
                if (!string.IsNullOrEmpty(authHeader))
                {
                    client.DefaultRequestHeaders.Remove("Authorization");
                    client.DefaultRequestHeaders.Add("Authorization", authHeader);
                }
                
                // Add trace ID header for correlation
                client.DefaultRequestHeaders.Remove("X-Trace-Id");
                client.DefaultRequestHeaders.Add("X-Trace-Id", traceId);

                _logger.LogInformation("Calling UserService for user {UserId} with TraceId: {TraceId}", userId, traceId);

                var response = await client.GetAsync($"/v1/users/{userId}/contact");

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var apiResponse = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<UserContactDto>>(content, new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower
                    });

                    if (apiResponse?.Success == true && apiResponse.Data != null)
                    {
                        _logger.LogInformation("Successfully retrieved contact info for user {UserId}", userId);
                        return apiResponse.Data;
                    }
                    
                    _logger.LogWarning("UserService returned unsuccessful response for user {UserId}", userId);
                    return null;
                }

                _logger.LogWarning(
                    "User service returned {StatusCode}. TraceId: {TraceId}, UserId: {UserId}",
                    response.StatusCode, traceId, userId);

                return null;
            }, "UserService");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("unavailable"))
        {
            _logger.LogError(
                "User service circuit breaker is open. TraceId: {TraceId}, UserId: {UserId}",
                traceId, userId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error calling user service. TraceId: {TraceId}, UserId: {UserId}", 
                traceId, userId);
            return null;
        }
    }

    /// <summary>
    /// Publish notification message to RabbitMQ queue
    /// </summary>
    private async Task PublishToQueueAsync(
        NotificationRequest request, 
        string traceId, 
        string notificationType,
        string routingKey,
        Guid notificationId)
    {
        var message = new NotificationMessage
        {
            TraceId = traceId,
            NotificationId = notificationId.ToString(),
            UserId = request.UserId,
            TemplateCode = request.TemplateCode,
            Variables = request.Variables,
            NotificationType = notificationType,
            Priority = request.Priority,
            Metadata = request.Metadata,
            CreatedAt = DateTime.UtcNow
        };

        // MassTransit handles publishing to the exchange with routing key
        await _publishEndpoint.Publish<INotificationMessage>(message, context =>
        {
            context.SetRoutingKey(routingKey);
            context.Headers.Set("X-Trace-Id", traceId);
            context.Headers.Set("X-Notification-Id", notificationId.ToString());
            context.Headers.Set("X-Notification-Type", notificationType);
        });

        _logger.LogInformation(
            "Published to queue: {RoutingKey}, NotificationId: {NotificationId}, TraceId: {TraceId}, NotificationType: {NotificationType}",
            routingKey, notificationId, traceId, notificationType);
    }

    /// <summary>
    /// Get notification status by ID
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ApiResponse<NotificationRecord>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetNotificationStatus(Guid id)
    {
        var notification = await _statusService.GetNotificationAsync(id);

        if (notification == null)
        {
            return NotFound(new ApiResponse<object>
            {
                Success = false,
                Message = "Notification not found.",
                Error = "not_found"
            });
        }

        // Authorization check - users can only view their own notifications
        if (!CanAccessUserResource(notification.UserId))
        {
            _logger.LogWarning(
                "Unauthorized notification access attempt. AuthenticatedUser: {AuthUser}, NotificationOwner: {Owner}",
                GetAuthenticatedUserId(), notification.UserId);
            
            return Forbid();
        }

        return Ok(new ApiResponse<NotificationRecord>
        {
            Success = true,
            Message = "Notification retrieved successfully.",
            Data = notification
        });
    }

    /// <summary>
    /// Get user's notification history with pagination
    /// </summary>
    [HttpGet("user/{userId}")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserNotifications(
        string userId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // Authorization check - users can only view their own notifications
        if (!CanAccessUserResource(userId))
        {
            _logger.LogWarning(
                "Unauthorized notification history access attempt. AuthenticatedUser: {AuthUser}, RequestedUser: {RequestedUser}",
                GetAuthenticatedUserId(), userId);
            
            return Forbid();
        }

        if (pageSize > 100) pageSize = 100; // Max 100 items per page
        if (page < 1) page = 1;

        var notifications = await _statusService.GetUserNotificationsAsync(userId, page, pageSize);
        var totalCount = await _statusService.GetTotalUserNotificationsAsync(userId);

        var response = new ApiResponse<object>
        {
            Success = true,
            Message = "User notifications retrieved successfully.",
            Data = new
            {
                notifications,
                pagination = new
                {
                    page,
                    page_size = pageSize,
                    total_count = totalCount,
                    total_pages = (int)Math.Ceiling(totalCount / (double)pageSize)
                }
            }
        };

        return Ok(response);
    }

    /// <summary>
    /// Update notification status (for use by email/push services)
    /// </summary>
    [HttpPost("{notificationPreference}/status")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateNotificationStatus(
        string notificationPreference,
        [FromBody] StatusUpdateRequest request)
    {
        // Validate notification preference
        var validPreferences = new[] { "email", "push" };
        if (!validPreferences.Contains(notificationPreference?.ToLowerInvariant()))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Message = $"Invalid notification preference: {notificationPreference}. Valid values are: email, push.",
                Error = "validation_error"
            });
        }

        // Parse notification ID
        if (!Guid.TryParse(request.NotificationId, out var notificationId))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Message = "Invalid notification_id format. Must be a valid GUID.",
                Error = "validation_error"
            });
        }

        // Validate status
        var validStatuses = new[] { "delivered", "pending", "failed" };
        if (!validStatuses.Contains(request.Status?.ToLowerInvariant()))
        {
            return BadRequest(new ApiResponse<object>
            {
                Success = false,
                Message = $"Invalid status: {request.Status}. Valid values are: delivered, pending, failed.",
                Error = "validation_error"
            });
        }

        // Get notification record
        var notification = await _statusService.GetNotificationAsync(notificationId);
        if (notification == null)
        {
            return NotFound(new ApiResponse<object>
            {
                Success = false,
                Message = "Notification not found.",
                Error = "not_found"
            });
        }

        // Update status
        await _statusService.UpdateStatusAsync(
            notificationId,
            request.Status!.ToLowerInvariant(),
            request.Error);

        _logger.LogInformation(
            "Notification status updated. NotificationId: {NotificationId}, Status: {Status}, NotificationPreference: {NotificationPreference}",
            notificationId, request.Status, notificationPreference);

        return Ok(new ApiResponse<object>
        {
            Success = true,
            Message = "Notification status updated successfully.",
            Data = new
            {
                notification_id = notificationId,
                status = request.Status.ToLowerInvariant(),
                updated_at = DateTime.UtcNow
            }
        });
    }

    /// <summary>
    /// Extract authenticated user ID from JWT claims
    /// </summary>
    private string? GetAuthenticatedUserId()
    {
        // Try multiple claim types for flexibility
        // User Service uses "user_id" in the JWT payload
        return User.FindFirst("user_id")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.Identity?.Name;
    }

    /// <summary>
    /// Extract user roles from JWT claims
    /// </summary>
    private IEnumerable<string> GetAuthenticatedUserRoles()
    {
        // Try different role claim names
        var roles = User.FindAll("role").Select(c => c.Value).ToList();
        if (!roles.Any())
        {
            roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        }
        return roles;
    }

    /// <summary>
    /// Check if the authenticated user can access another user's resources
    /// </summary>
    private bool CanAccessUserResource(string requestedUserId)
    {
        var authenticatedUserId = GetAuthenticatedUserId();
        var roles = GetAuthenticatedUserRoles();

        // Admin can access any user's resources
        if (roles.Contains("admin", StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        // Users can only access their own resources
        return authenticatedUserId == requestedUserId;
    }
}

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
[Route("v1/notifications")]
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
        
        // Use idempotency key from request or generate one from trace ID
        var idempotencyKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey) 
            ? request.IdempotencyKey 
            : traceId;

        _logger.LogInformation(
            "Received notification request. TraceId: {TraceId}, UserId: {UserId}, TemplateKey: {TemplateKey}, Channel: {Channel}, IdempotencyKey: {IdempotencyKey}",
            traceId, request.UserId, request.TemplateKey, request.Channel, idempotencyKey);

        try
        {
            // 2. VALIDATE REQUEST
            if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.TemplateKey))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Invalid request: user_id and template_key are required.",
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

            // Validate channel
            var validChannels = new[] { "email", "push", "sms" };
            if (!validChannels.Contains(request.Channel?.ToLowerInvariant()))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = $"Invalid channel: {request.Channel}. Valid channels are: email, push, sms.",
                    Error = "validation_error"
                });
            }

            // 3. CHECK IDEMPOTENCY
            var (isDuplicate, existingNotificationId) = await _idempotencyService.CheckIdempotencyAsync(idempotencyKey);
            
            if (isDuplicate && existingNotificationId.HasValue)
            {
                _logger.LogInformation(
                    "Duplicate request detected. IdempotencyKey: {IdempotencyKey}, NotificationId: {NotificationId}",
                    idempotencyKey, existingNotificationId.Value);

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
            var notificationRecord = await _statusService.CreateNotificationRecordAsync(
                request.UserId,
                request.TemplateKey,
                request.Channel!.ToLowerInvariant(),
                request.Variables,
                idempotencyKey,
                traceId);

            _logger.LogInformation(
                "Created notification record. NotificationId: {NotificationId}, IdempotencyKey: {IdempotencyKey}",
                notificationRecord.Id, idempotencyKey);

            // 5. CALL USER SERVICE (Optional - for enhanced routing)
            // This can be used to validate user exists or get additional user info
            // For now, we'll rely on the channel specified in the request
            var userPrefs = await GetUserPreferencesAsync(request.UserId, traceId);

            // 6. ROUTE TO APPROPRIATE QUEUE BASED ON CHANNEL
            var channel = request.Channel!.ToLowerInvariant();
            string queueName;

            switch (channel)
            {
                case "email":
                    queueName = "email.queue";
                    break;
                case "push":
                    queueName = "push.queue";
                    break;
                case "sms":
                    queueName = "sms.queue";
                    break;
                default:
                    queueName = "email.queue"; // fallback
                    break;
            }

            // 7. PUBLISH TO QUEUE
            await PublishToQueueAsync(
                request, 
                traceId, 
                channel, 
                queueName,
                notificationRecord.Id);

            // 8. UPDATE STATUS TO QUEUED
            await _statusService.UpdateStatusAsync(
                notificationRecord.Id, 
                NotificationStatus.Queued,
                null);

            _logger.LogInformation(
                "Notification queued successfully. NotificationId: {NotificationId}, Channel: {Channel}, Queue: {Queue}",
                notificationRecord.Id, channel, queueName);

            // 9. RETURN 202 ACCEPTED
            var response = new ApiResponse<object>
            {
                Success = true,
                Message = "Notification request queued successfully.",
                Data = new 
                { 
                    notification_id = notificationRecord.Id,
                    trace_id = traceId,
                    channel = channel,
                    status = NotificationStatus.Queued
                }
            };

            return Accepted(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error processing notification request. TraceId: {TraceId}, IdempotencyKey: {IdempotencyKey}",
                traceId, idempotencyKey);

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
                // Get the authenticated HTTP client (ServiceAuthHandler will add Bearer token automatically)
                var client = _httpClientFactory.CreateClient("UserService");
                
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
            TemplateKey = request.TemplateKey,
            Variables = request.Variables,
            NotificationType = notificationType,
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
    /// Extract authenticated user ID from JWT claims
    /// </summary>
    private string? GetAuthenticatedUserId()
    {
        // Try multiple claim types for flexibility
        return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("user_id")?.Value;
    }

    /// <summary>
    /// Extract user roles from JWT claims
    /// </summary>
    private IEnumerable<string> GetAuthenticatedUserRoles()
    {
        return User.FindAll(ClaimTypes.Role).Select(c => c.Value);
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

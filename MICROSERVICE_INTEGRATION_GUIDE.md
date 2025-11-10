# Microservice Integration Guide - NotificationGateway v2.0

## Overview

This guide explains how microservices should integrate with the updated NotificationGateway. The gateway has been restructured to support a more robust notification system with proper typing, priority handling, and metadata support.

---

## Architecture Overview

```
┌─────────────────┐      ┌──────────────────┐      ┌─────────────────┐
│                 │      │                  │      │                 │
│  Any Service    │─────▶│ Notification     │─────▶│   RabbitMQ      │
│  (Authenticated)│ HTTP │ Gateway          │ AMQP │   Queues        │
│                 │      │                  │      │                 │
└─────────────────┘      └──────────────────┘      └─────────────────┘
                               │                            │
                               │                            ▼
                               ▼                    ┌─────────────────┐
                         ┌──────────────────┐      │                 │
                         │                  │      │  Email Service  │
                         │  User Service    │      │  Push Service   │
                         │  (User Info)     │      │                 │
                         │                  │      └─────────────────┘
                         └──────────────────┘              │
                                                            │
                                                            ▼
                                                    ┌─────────────────┐
                                                    │  Status Update  │
                                                    │  to Gateway     │
                                                    └─────────────────┘
```

---

## 1. Sending Notifications (Any Service → Gateway)

### Endpoint
```
POST /api/v1/notifications/
```

### Authentication Required
- **Bearer Token (JWT)** in Authorization header
- Token must contain `user_id` claim
- Users can only send notifications for themselves (unless admin)

### Request Payload

```json
{
  "notification_type": "email" | "push",
  "user_id": "uuid-string",
  "template_code": "welcome_email" | "/path/to/template",
  "variables": {
    "name": "John Doe",
    "link": "https://example.com/verify",
    "meta": {
      "additional_key": "additional_value"
    }
  },
  "request_id": "unique-request-identifier",
  "priority": 0,
  "metadata": {
    "source_service": "auth-service",
    "event_type": "user_registration",
    "timestamp": "2025-11-10T20:00:00Z"
  }
}
```

### Field Descriptions

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `notification_type` | enum | ✅ Yes | Either `"email"` or `"push"` |
| `user_id` | string (UUID) | ✅ Yes | The user to send notification to |
| `template_code` | string | ✅ Yes | Template identifier or path |
| `variables` | object | ✅ Yes | User data for template substitution |
| `variables.name` | string | ✅ Yes | User's name |
| `variables.link` | string (URL) | ✅ Yes | Action link/URL |
| `variables.meta` | object | ❌ No | Additional template variables |
| `request_id` | string | ✅ Yes | Unique identifier for idempotency |
| `priority` | integer | ❌ No | Priority level (default: 0) |
| `metadata` | object | ❌ No | Additional tracking metadata |

### Response (202 Accepted)

```json
{
  "success": true,
  "message": "Notification request queued successfully.",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "trace_id": "abc123-trace-id",
    "notification_type": "email",
    "status": "pending"
  }
}
```

### Error Responses

#### 400 Bad Request - Invalid Payload
```json
{
  "success": false,
  "message": "Invalid request: user_id and template_code are required.",
  "error": "validation_error"
}
```

#### 403 Forbidden - Unauthorized
```json
{
  "success": false,
  "message": "Access denied",
  "error": "forbidden"
}
```

#### 409 Conflict - Duplicate Request (Idempotency)
```json
{
  "success": true,
  "message": "Notification already processed (duplicate request).",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "trace_id": "abc123-trace-id",
    "status": "delivered",
    "is_duplicate": true
  }
}
```

---

## 2. Example: Auth Service Integration

### Use Case: Send Welcome Email After Registration

```csharp
public async Task SendWelcomeEmailAsync(string userId, string userName, string verificationLink)
{
    using var httpClient = _httpClientFactory.CreateClient("NotificationGateway");
    
    // Add JWT token from the registered user
    httpClient.DefaultRequestHeaders.Authorization = 
        new AuthenticationHeaderValue("Bearer", _userToken);
    
    var request = new
    {
        notification_type = "email",
        user_id = userId,
        template_code = "welcome_email",
        variables = new
        {
            name = userName,
            link = verificationLink,
            meta = new
            {
                registration_date = DateTime.UtcNow.ToString("yyyy-MM-dd")
            }
        },
        request_id = $"welcome-{userId}-{Guid.NewGuid()}",
        priority = 1,
        metadata = new
        {
            source_service = "auth-service",
            event_type = "user_registration",
            timestamp = DateTime.UtcNow
        }
    };
    
    var response = await httpClient.PostAsJsonAsync("/v1/notifications", request);
    
    if (response.IsSuccessStatusCode)
    {
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        _logger.LogInformation("Notification queued: {NotificationId}", 
            result?.Data?.notification_id);
    }
    else
    {
        _logger.LogError("Failed to queue notification: {StatusCode}", 
            response.StatusCode);
    }
}
```

### Use Case: Send Push Notification for New Message

```javascript
// Node.js/Express example
async function sendPushNotification(userId, senderName, messagePreview) {
  try {
    const response = await axios.post(
      'http://notification-gateway:5000/v1/notifications',
      {
        notification_type: 'push',
        user_id: userId,
        template_code: 'new_message',
        variables: {
          name: senderName,
          link: `https://app.example.com/messages/${messageId}`,
          meta: {
            message_preview: messagePreview,
            sender_id: senderId
          }
        },
        request_id: `msg-${messageId}-${Date.now()}`,
        priority: 2, // Higher priority for messages
        metadata: {
          source_service: 'messaging-service',
          event_type: 'new_message',
          timestamp: new Date().toISOString()
        }
      },
      {
        headers: {
          'Authorization': `Bearer ${userJwt}`,
          'Content-Type': 'application/json'
        }
      }
    );
    
    console.log('Notification queued:', response.data.data.notification_id);
  } catch (error) {
    console.error('Failed to queue notification:', error.response?.data);
  }
}
```

---

## 3. Email/Push Services (Consuming from Queue)

### Message Queue Structure

The gateway publishes messages to RabbitMQ with the following structure:

#### Exchange: `notification.exchange`
#### Routing Keys:
- `email.queue` - For email notifications
- `push.queue` - For push notifications

### Message Format Received from Queue

```json
{
  "traceId": "abc123-trace-id",
  "notificationId": "550e8400-e29b-41d4-a716-446655440000",
  "userId": "user-uuid-here",
  "templateCode": "welcome_email",
  "variables": {
    "name": "John Doe",
    "link": "https://example.com/verify",
    "meta": {
      "registration_date": "2025-11-10"
    }
  },
  "notificationType": "email",
  "priority": 1,
  "metadata": {
    "source_service": "auth-service",
    "event_type": "user_registration",
    "timestamp": "2025-11-10T20:00:00Z"
  },
  "createdAt": "2025-11-10T20:11:59.123Z"
}
```

### Email Service Example (C#)

```csharp
public class EmailConsumer : IConsumer<INotificationMessage>
{
    private readonly ILogger<EmailConsumer> _logger;
    private readonly IEmailSender _emailSender;
    private readonly IHttpClientFactory _httpClientFactory;
    
    public async Task Consume(ConsumeContext<INotificationMessage> context)
    {
        var message = context.Message;
        
        _logger.LogInformation(
            "Processing email notification. NotificationId: {NotificationId}, TraceId: {TraceId}",
            message.NotificationId, message.TraceId);
        
        try
        {
            // 1. Fetch user email from User Service (if not in message)
            var userEmail = await GetUserEmailAsync(message.UserId);
            
            // 2. Load and render template
            var emailBody = await RenderTemplateAsync(
                message.TemplateCode, 
                message.Variables);
            
            // 3. Send email
            await _emailSender.SendAsync(
                to: userEmail,
                subject: GetSubjectForTemplate(message.TemplateCode),
                body: emailBody,
                priority: message.Priority);
            
            // 4. Update notification status to "delivered"
            await UpdateNotificationStatusAsync(
                message.NotificationId,
                "delivered",
                timestamp: DateTime.UtcNow);
            
            _logger.LogInformation(
                "Email sent successfully. NotificationId: {NotificationId}",
                message.NotificationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Failed to send email. NotificationId: {NotificationId}",
                message.NotificationId);
            
            // Update notification status to "failed"
            await UpdateNotificationStatusAsync(
                message.NotificationId,
                "failed",
                error: ex.Message);
            
            throw; // Re-throw for retry handling
        }
    }
    
    private async Task<string> RenderTemplateAsync(
        string templateCode, 
        UserData variables)
    {
        // Load template and substitute variables
        var template = await _templateLoader.LoadAsync(templateCode);
        
        return template
            .Replace("{{name}}", variables.Name)
            .Replace("{{link}}", variables.Link)
            // Add more substitutions as needed
            .Replace("{{meta.key}}", variables.Meta?["key"]?.ToString());
    }
}
```

### Push Service Example (Node.js)

```javascript
// RabbitMQ Consumer
const amqp = require('amqplib');
const admin = require('firebase-admin'); // Or your push provider

async function consumePushNotifications() {
  const connection = await amqp.connect(process.env.RABBITMQ_URL);
  const channel = await connection.createChannel();
  
  await channel.assertQueue('push.queue', { durable: true });
  
  channel.consume('push.queue', async (msg) => {
    const message = JSON.parse(msg.content.toString());
    
    console.log(`Processing push notification: ${message.notificationId}`);
    
    try {
      // 1. Get user's push token
      const pushToken = await getUserPushToken(message.userId);
      
      if (!pushToken) {
        console.warn(`No push token for user: ${message.userId}`);
        await updateNotificationStatus(
          message.notificationId,
          'failed',
          'No push token available'
        );
        channel.ack(msg);
        return;
      }
      
      // 2. Send push notification
      const notification = {
        token: pushToken,
        notification: {
          title: message.variables.name,
          body: message.variables.meta?.message_preview || 'New notification'
        },
        data: {
          link: message.variables.link,
          notification_id: message.notificationId
        },
        priority: message.priority >= 2 ? 'high' : 'normal'
      };
      
      await admin.messaging().send(notification);
      
      // 3. Update status to delivered
      await updateNotificationStatus(
        message.notificationId,
        'delivered',
        null
      );
      
      console.log(`Push sent successfully: ${message.notificationId}`);
      channel.ack(msg);
      
    } catch (error) {
      console.error(`Failed to send push: ${message.notificationId}`, error);
      
      // Update status to failed
      await updateNotificationStatus(
        message.notificationId,
        'failed',
        error.message
      );
      
      // Reject and requeue for retry
      channel.nack(msg, false, true);
    }
  });
}
```

---

## 4. Status Updates (Email/Push Service → Gateway)

### Endpoint
```
POST /api/v1/notifications/{notification_preference}/status
```

### Path Parameters
- `notification_preference`: Either `"email"` or `"push"`

### Authentication Required
- **Bearer Token (JWT)** - Service-to-service authentication
- Or use the `ServiceAuthHandler` configured in the gateway

### Request Payload

```json
{
  "notification_id": "550e8400-e29b-41d4-a716-446655440000",
  "status": "delivered" | "pending" | "failed",
  "timestamp": "2025-11-10T20:30:00Z",
  "error": "Optional error message if status is failed"
}
```

### Field Descriptions

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `notification_id` | string (UUID) | ✅ Yes | The notification ID from the queue message |
| `status` | enum | ✅ Yes | One of: `"delivered"`, `"pending"`, `"failed"` |
| `timestamp` | string (ISO 8601) | ❌ No | When the status change occurred |
| `error` | string | ❌ No | Error message (required if status is "failed") |

### Response (200 OK)

```json
{
  "success": true,
  "message": "Notification status updated successfully.",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "status": "delivered",
    "updated_at": "2025-11-10T20:30:00Z"
  }
}
```

### Example: Updating Status from Email Service

```csharp
private async Task UpdateNotificationStatusAsync(
    string notificationId, 
    string status, 
    string? error = null)
{
    using var httpClient = _httpClientFactory.CreateClient("NotificationGateway");
    
    // Add service authentication token
    httpClient.DefaultRequestHeaders.Authorization = 
        new AuthenticationHeaderValue("Bearer", _serviceToken);
    
    var request = new
    {
        notification_id = notificationId,
        status = status,
        timestamp = DateTime.UtcNow,
        error = error
    };
    
    var response = await httpClient.PostAsJsonAsync(
        "/v1/notifications/email/status", 
        request);
    
    if (!response.IsSuccessStatusCode)
    {
        _logger.LogError(
            "Failed to update notification status. NotificationId: {NotificationId}, Status: {Status}",
            notificationId, status);
    }
}
```

### Example: Updating Status from Push Service (Node.js)

```javascript
async function updateNotificationStatus(notificationId, status, error = null) {
  try {
    await axios.post(
      `http://notification-gateway:5000/v1/notifications/push/status`,
      {
        notification_id: notificationId,
        status: status,
        timestamp: new Date().toISOString(),
        error: error
      },
      {
        headers: {
          'Authorization': `Bearer ${SERVICE_TOKEN}`,
          'Content-Type': 'application/json'
        }
      }
    );
    
    console.log(`Status updated: ${notificationId} -> ${status}`);
  } catch (error) {
    console.error(`Failed to update status for ${notificationId}:`, error.message);
  }
}
```

---

## 5. User Service Integration

### What User Service Should Provide

The gateway may call the User Service to:
1. Validate user existence
2. Get user contact information (email, push token)
3. Check user notification preferences

### Expected Endpoint

```
GET /api/v1/users/{userId}/contact
```

### Expected Response Format

```json
{
  "success": true,
  "data": {
    "user_id": "550e8400-e29b-41d4-a716-446655440000",
    "email": "user@example.com",
    "push_token": "firebase-token-here",
    "prefers_email": true,
    "prefers_push": true
  }
}
```

### Creating Users (Optional Integration)

If you want to create users through the gateway, implement:

```
POST /api/v1/users/
```

Request:
```json
{
  "name": "John Doe",
  "email": "john@example.com",
  "push_token": "optional-token",
  "preferences": {
    "email": true,
    "push": true
  },
  "password": "securepassword123"
}
```

---

## 6. Service-to-Service Authentication

### Option 1: JWT with Service Account

Each service should have a service account JWT token with:
- Long expiration (e.g., 30 days)
- Service identifier in claims
- Appropriate permissions

```json
{
  "sub": "email-service",
  "role": "service",
  "service_name": "email-service",
  "exp": 1731456000
}
```

### Option 2: API Key in Header

```http
X-API-Key: your-service-api-key
```

### Configuration in Service

```csharp
// appsettings.json
{
  "NotificationGateway": {
    "BaseUrl": "http://notification-gateway:5000",
    "ServiceToken": "your-jwt-token-here"
  }
}

// Startup.cs or Program.cs
services.AddHttpClient("NotificationGateway", client =>
{
    client.BaseAddress = new Uri(configuration["NotificationGateway:BaseUrl"]);
    client.DefaultRequestHeaders.Authorization = 
        new AuthenticationHeaderValue("Bearer", 
            configuration["NotificationGateway:ServiceToken"]);
});
```

---

## 7. Error Handling & Retries

### Idempotency
- Always use a unique `request_id` per notification
- The gateway will detect duplicates and return the existing notification
- Safe to retry failed requests with the same `request_id`

### Retry Strategy for Services

```csharp
// Polly retry policy example
var retryPolicy = Policy
    .Handle<HttpRequestException>()
    .OrResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: retryAttempt => 
            TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
        onRetry: (outcome, timespan, retryCount, context) =>
        {
            _logger.LogWarning(
                "Retry {RetryCount} after {Delay}s due to {Reason}",
                retryCount, timespan.TotalSeconds, outcome.Exception?.Message);
        });
```

### Queue Consumer Retry

```javascript
// RabbitMQ with retry
channel.consume('email.queue', async (msg) => {
  try {
    await processEmail(msg);
    channel.ack(msg);
  } catch (error) {
    const retryCount = (msg.properties.headers['x-retry-count'] || 0) + 1;
    
    if (retryCount <= 3) {
      // Requeue with retry count
      channel.nack(msg, false, true);
    } else {
      // Max retries reached, move to dead letter queue
      channel.nack(msg, false, false);
      await updateNotificationStatus(message.notificationId, 'failed', error.message);
    }
  }
});
```

---

## 8. Complete Flow Diagram

```
┌─────────────┐
│ Auth Service│ (User registers)
└──────┬──────┘
       │ 1. POST /v1/notifications
       │    {notification_type: "email", ...}
       ▼
┌──────────────────┐
│ Notification     │ 2. Validate & Create Record
│ Gateway          │    Status: "pending"
└────┬──────┬──────┘
     │      │ 3. Publish to Queue
     │      ▼
     │  ┌─────────────┐
     │  │  RabbitMQ   │
     │  │ email.queue │
     │  └──────┬──────┘
     │         │ 4. Consume Message
     │         ▼
     │  ┌──────────────┐
     │  │ Email Service│
     │  └──────┬───────┘
     │         │ 5. Fetch user email
     │         ▼
     │  ┌──────────────┐
     │  │ User Service │
     │  └──────┬───────┘
     │         │ 6. Return email
     │         ▼
     │  ┌──────────────┐
     │  │ Email Service│ 7. Send Email
     │  └──────┬───────┘
     │         │ 8. POST /v1/notifications/email/status
     │         │    {status: "delivered"}
     ▼         ▼
┌──────────────────┐
│ Notification     │ 9. Update Record
│ Gateway          │    Status: "delivered"
└──────────────────┘
```

---

## 9. Summary of Changes from v1

### Breaking Changes
1. ✅ `channel` → `notification_type` (enum: "email" | "push")
2. ✅ `template_key` → `template_code`
3. ✅ `idempotency_key` → `request_id`
4. ✅ `variables` now expects structured `UserData` object
5. ✅ Status values changed: removed "queued" and "sent"

### New Features
1. ✅ `priority` field for prioritization
2. ✅ `metadata` field for tracking and debugging
3. ✅ Structured `variables.meta` for flexible data
4. ✅ Dedicated status update endpoint per notification type
5. ✅ Better validation and error messages

### Migration Checklist for Services
- [ ] Update notification request payload structure
- [ ] Use `notification_type` enum instead of `channel` string
- [ ] Rename `template_key` to `template_code`
- [ ] Update `variables` to use structured format
- [ ] Generate unique `request_id` per notification
- [ ] Update queue consumers to handle new message format
- [ ] Update status callback to use new endpoint format
- [ ] Test idempotency with same `request_id`
- [ ] Handle new error response formats

---

## 10. Testing

### Test Scenarios

1. **Happy Path**
   - Send notification → Check 202 response → Verify queue message

2. **Idempotency**
   - Send same request twice → Second returns existing notification

3. **Authorization**
   - Try sending notification for another user → Expect 403

4. **Invalid Data**
   - Missing required fields → Expect 400
   - Invalid notification_type → Expect 400
   - Invalid status value → Expect 400

5. **Status Updates**
   - Update to "delivered" → Verify timestamp updated
   - Update to "failed" with error → Verify error stored

---

## Need Help?

Contact the NotificationGateway team or refer to:
- API Documentation: `/swagger`
- Source Code: `NotificationGateway/Controllers/NotificationsController.cs`
- Models: `NotificationGateway/Models/`

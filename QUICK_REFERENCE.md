# NotificationGateway v2.0 - Quick Reference

## 🚀 Quick Start for Services

### 1️⃣ Send a Notification

```bash
POST /api/v1/notifications/
Authorization: Bearer {user-jwt-token}
Content-Type: application/json

{
  "notification_type": "email",           # "email" or "push"
  "user_id": "user-uuid",
  "template_code": "welcome_email",
  "variables": {
    "name": "John Doe",
    "link": "https://example.com/verify",
    "meta": { "key": "value" }
  },
  "request_id": "unique-id-123",          # For idempotency
  "priority": 1,                           # 0 = normal, higher = priority
  "metadata": { "source": "auth-service" }
}
```

**Response:** `202 Accepted`
```json
{
  "success": true,
  "data": {
    "notification_id": "uuid",
    "trace_id": "trace-123",
    "notification_type": "email",
    "status": "pending"
  }
}
```

---

### 2️⃣ Consume Queue Messages (Email/Push Service)

**Queue:** `email.queue` or `push.queue`

**Message Format:**
```json
{
  "notificationId": "uuid",
  "userId": "user-uuid",
  "templateCode": "welcome_email",
  "variables": {
    "name": "John Doe",
    "link": "https://...",
    "meta": {}
  },
  "notificationType": "email",
  "priority": 1,
  "metadata": {},
  "traceId": "trace-123",
  "createdAt": "2025-11-10T20:00:00Z"
}
```

---

### 3️⃣ Update Status (After Processing)

```bash
POST /api/v1/notifications/{email|push}/status
Authorization: Bearer {service-token}
Content-Type: application/json

{
  "notification_id": "uuid",
  "status": "delivered",                  # "delivered", "pending", or "failed"
  "timestamp": "2025-11-10T20:30:00Z",
  "error": null                            # Include error message if status is "failed"
}
```

**Response:** `200 OK`
```json
{
  "success": true,
  "data": {
    "notification_id": "uuid",
    "status": "delivered",
    "updated_at": "2025-11-10T20:30:00Z"
  }
}
```

---

## 📊 Data Models

### NotificationRequest
```typescript
{
  notification_type: "email" | "push"    // REQUIRED
  user_id: string (UUID)                 // REQUIRED
  template_code: string                  // REQUIRED (e.g., "welcome_email" or path)
  variables: {                           // REQUIRED
    name: string                         // REQUIRED
    link: string (URL)                   // REQUIRED
    meta?: object                        // OPTIONAL
  }
  request_id: string                     // REQUIRED (for idempotency)
  priority?: number                      // OPTIONAL (default: 0)
  metadata?: object                      // OPTIONAL
}
```

### StatusUpdateRequest
```typescript
{
  notification_id: string (UUID)         // REQUIRED
  status: "delivered" | "pending" | "failed"  // REQUIRED
  timestamp?: string (ISO 8601)          // OPTIONAL
  error?: string                         // OPTIONAL (required if status is "failed")
}
```

---

## 🔄 Service Communication Flow

```
1. Service → Gateway
   POST /v1/notifications
   Creates notification record (status: "pending")
   Returns notification_id

2. Gateway → RabbitMQ
   Publishes to email.queue or push.queue
   Message includes all notification details

3. RabbitMQ → Email/Push Service
   Service consumes message
   Processes notification (sends email/push)

4. Email/Push Service → Gateway
   POST /v1/notifications/{type}/status
   Updates status to "delivered" or "failed"

5. Gateway → Database
   Updates notification record with final status
```

---

## 🔐 Authentication

### For Sending Notifications
- **User JWT Token** required
- Must contain `user_id` claim
- Users can only send notifications for themselves

### For Status Updates
- **Service Token** required
- Service-to-service authentication
- Configure in your service's HTTP client

---

## ⚠️ Important Changes from v1

| Old (v1) | New (v2) | Notes |
|----------|----------|-------|
| `channel` | `notification_type` | Now enum: "email" or "push" |
| `template_key` | `template_code` | Can be key or path |
| `idempotency_key` | `request_id` | For duplicate detection |
| `variables` (dict) | `variables` (object) | Structured UserData format |
| Status: "queued" | Status: "pending" | Simplified statuses |
| Status: "sent" | ❌ Removed | Only pending/delivered/failed |

---

## 🎯 Priority Levels

- **0** - Normal (default)
- **1** - Medium priority
- **2+** - High priority (expedited processing)

Email/Push services should prioritize higher values first.

---

## 🔁 Idempotency

- Use the same `request_id` for retries
- Gateway detects duplicates automatically
- Returns existing notification if duplicate detected
- Safe to retry failed requests

**Example:**
```bash
# First request
request_id: "welcome-user123-20251110"
Response: 202 Accepted, notification_id: uuid-1

# Retry with same request_id
request_id: "welcome-user123-20251110"
Response: 202 Accepted, notification_id: uuid-1 (same!)
            is_duplicate: true
```

---

## 📝 Example Templates

### Template Codes
- `welcome_email` - Welcome new users
- `password_reset` - Password reset emails
- `verification_email` - Email verification
- `new_message` - New message notification (push)
- `order_confirmation` - Order confirmations

### Template Variables
All templates receive:
- `{{name}}` - User's name
- `{{link}}` - Action URL
- `{{meta.*}}` - Any custom data in meta object

---

## 🧪 Testing with cURL

### Send Email Notification
```bash
curl -X POST http://localhost:5000/v1/notifications \
  -H "Authorization: Bearer YOUR_JWT_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notification_type": "email",
    "user_id": "550e8400-e29b-41d4-a716-446655440000",
    "template_code": "welcome_email",
    "variables": {
      "name": "John Doe",
      "link": "https://example.com/verify",
      "meta": {}
    },
    "request_id": "test-123",
    "priority": 1,
    "metadata": {}
  }'
```

### Update Status
```bash
curl -X POST http://localhost:5000/v1/notifications/email/status \
  -H "Authorization: Bearer SERVICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "status": "delivered",
    "timestamp": "2025-11-10T20:30:00Z"
  }'
```

---

## 🐛 Common Errors

| Error Code | Issue | Solution |
|------------|-------|----------|
| 400 | Missing required fields | Check request payload matches schema |
| 400 | Invalid notification_type | Use "email" or "push" only |
| 400 | Invalid status | Use "delivered", "pending", or "failed" |
| 403 | Forbidden | Check JWT token and user_id match |
| 404 | Notification not found | Verify notification_id exists |
| 409 | Duplicate (idempotency) | This is OK! Returns existing notification |

---

## 📚 Full Documentation

See [MICROSERVICE_INTEGRATION_GUIDE.md](./MICROSERVICE_INTEGRATION_GUIDE.md) for:
- Complete architecture diagrams
- Code examples (C#, Node.js)
- Queue consumer implementations
- Error handling strategies
- Retry policies
- Testing scenarios

---

## 🆘 Support

- Swagger UI: `http://localhost:5000/swagger`
- Source: `NotificationGateway/Controllers/NotificationsController.cs`
- Models: `NotificationGateway/Models/`

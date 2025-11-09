# Snake Case Naming Convention Guide

This document outlines the snake_case naming convention used throughout the NotificationGateway API.

## Overview

The NotificationGateway API uses **snake_case** for all JSON properties in requests and responses. This ensures consistency with common API standards and improves interoperability with various client languages.

## Configuration

The API is configured to use snake_case via:
```csharp
// Program.cs
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });
```

## API Request/Response Examples

### POST /v1/notifications

**Request Body** (snake_case):
```json
{
  "user_id": "user_123",
  "template_key": "welcome_email",
  "channel": "email",
  "variables": {
    "name": "John Doe",
    "action_url": "https://example.com/verify"
  },
  "idempotency_key": "req_abc123xyz"
}
```

**Response** (snake_case):
```json
{
  "success": true,
  "message": "Notification queued successfully",
  "data": {
    "notification_id": "notif_789xyz",
    "user_id": "user_123",
    "template_key": "welcome_email",
    "channel": "email",
    "status": "queued",
    "created_at": "2025-01-09T10:30:00Z",
    "correlation_id": "trace_456def"
  },
  "error": null,
  "meta": null
}
```

### GET /v1/notifications/{id}

**Response** (snake_case):
```json
{
  "success": true,
  "data": {
    "id": "01234567-89ab-cdef-0123-456789abcdef",
    "idempotency_key": "req_abc123xyz",
    "user_id": "user_123",
    "template_key": "welcome_email",
    "channel": "email",
    "status": "delivered",
    "variables": {
      "name": "John Doe",
      "action_url": "https://example.com/verify"
    },
    "retry_count": 0,
    "correlation_id": "trace_456def",
    "created_at": "2025-01-09T10:30:00Z",
    "updated_at": "2025-01-09T10:30:15Z"
  },
  "message": "Notification retrieved successfully",
  "error": null
}
```

### GET /v1/notifications/user/{user_id}

**Response** (snake_case):
```json
{
  "success": true,
  "data": [
    {
      "id": "01234567-89ab-cdef-0123-456789abcdef",
      "user_id": "user_123",
      "template_key": "welcome_email",
      "channel": "email",
      "status": "delivered",
      "created_at": "2025-01-09T10:30:00Z",
      "updated_at": "2025-01-09T10:30:15Z"
    }
  ],
  "meta": {
    "total": 1,
    "limit": 10,
    "page": 1,
    "total_pages": 1,
    "has_next": false,
    "has_previous": false
  },
  "message": "Notifications retrieved successfully"
}
```

## Model Property Mapping

All C# models use `[JsonPropertyName]` attributes to ensure proper snake_case serialization:

### NotificationRequest
| C# Property | JSON Property | Type |
|------------|---------------|------|
| UserId | user_id | string |
| TemplateKey | template_key | string |
| Channel | channel | string |
| Variables | variables | Dictionary<string, string> |
| IdempotencyKey | idempotency_key | string? |

### UserContactDto
| C# Property | JSON Property | Type |
|------------|---------------|------|
| UserId | user_id | string |
| Email | email | string? |
| PushToken | push_token | string? |
| PrefersEmail | prefers_email | bool |
| PrefersPush | prefers_push | bool |

### ApiResponse
| C# Property | JSON Property | Type |
|------------|---------------|------|
| Success | success | bool |
| Data | data | T? |
| Error | error | string? |
| Message | message | string |
| Meta | meta | PaginationMeta? |

### PaginationMeta
| C# Property | JSON Property | Type |
|------------|---------------|------|
| Total | total | int |
| Limit | limit | int |
| Page | page | int |
| TotalPages | total_pages | int |
| HasNext | has_next | bool |
| HasPrevious | has_previous | bool |

## Database Schema

The database also uses snake_case for column names:

**notification_records table:**
- `id` (UUID, PK)
- `idempotency_key` (TEXT, UNIQUE)
- `user_id` (TEXT)
- `template_key` (TEXT)
- `channel` (TEXT)
- `status` (TEXT)
- `variables` (JSONB)
- `retry_count` (INTEGER)
- `correlation_id` (TEXT)
- `created_at` (TIMESTAMP)
- `updated_at` (TIMESTAMP)

## Error Responses

Error responses also follow snake_case:

```json
{
  "success": false,
  "data": null,
  "error": "User service unavailable",
  "message": "Failed to fetch user contact information"
}
```

## Integration with UserService

The UserService API endpoint expects and returns snake_case:

**GET /v1/users/{user_id}/contact**

Response:
```json
{
  "success": true,
  "data": {
    "user_id": "user_123",
    "email": "john@example.com",
    "push_token": "fcm_token_xyz",
    "prefers_email": true,
    "prefers_push": true,
    "is_active": true,
    "email_verified": true
  }
}
```

## Client Implementation Examples

### cURL
```bash
curl -X POST https://api.example.com/v1/notifications \
  -H "Content-Type: application/json" \
  -H "X-Trace-Id: trace_123" \
  -d '{
    "user_id": "user_123",
    "template_key": "welcome_email",
    "channel": "email",
    "variables": {
      "name": "John Doe"
    },
    "idempotency_key": "req_abc123"
  }'
```

### JavaScript (Fetch API)
```javascript
const response = await fetch('https://api.example.com/v1/notifications', {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    'X-Trace-Id': 'trace_123'
  },
  body: JSON.stringify({
    user_id: 'user_123',
    template_key: 'welcome_email',
    channel: 'email',
    variables: {
      name: 'John Doe'
    },
    idempotency_key: 'req_abc123'
  })
});

const data = await response.json();
console.log(data.data.notification_id);
```

### Python (requests)
```python
import requests

response = requests.post(
    'https://api.example.com/v1/notifications',
    headers={
        'Content-Type': 'application/json',
        'X-Trace-Id': 'trace_123'
    },
    json={
        'user_id': 'user_123',
        'template_key': 'welcome_email',
        'channel': 'email',
        'variables': {
            'name': 'John Doe'
        },
        'idempotency_key': 'req_abc123'
    }
)

data = response.json()
print(data['data']['notification_id'])
```

## Benefits of snake_case

1. **Language Agnostic**: snake_case is the standard in Python, Ruby, and many other languages
2. **RESTful Convention**: Many popular APIs (Stripe, Slack, GitHub) use snake_case
3. **Database Consistency**: PostgreSQL column names naturally use snake_case
4. **Readability**: snake_case is easier to read than camelCase for multi-word identifiers
5. **Consistency**: Single naming convention across API, database, and message queue

## Notes

- The API is **case-insensitive** for incoming requests (both snake_case and camelCase are accepted)
- All outgoing responses use **snake_case** only
- Internal C# code continues to use PascalCase per .NET conventions
- JSON serialization handles the conversion automatically

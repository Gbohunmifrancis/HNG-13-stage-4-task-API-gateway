# Microservices Integration Specification

This document defines the contracts and authentication requirements for all services in the distributed notification system.

## Architecture Overview

```
┌─────────────────────────────────────────────────────────────┐
│                     API Gateway / Load Balancer              │
└─────────────────────────────────────────────────────────────┘
                              │
              ┌───────────────┼───────────────┐
              │               │               │
              ▼               ▼               ▼
    ┌─────────────┐  ┌──────────────┐  ┌─────────────┐
    │   User      │  │ Notification │  │  Template   │
    │  Service    │  │   Gateway    │  │  Service    │
    └─────────────┘  └──────────────┘  └─────────────┘
           │                 │                 │
           │                 │                 │
           │         ┌───────┴────────┐        │
           │         │                │        │
           ▼         ▼                ▼        ▼
    ┌─────────────────────────────────────────────────┐
    │              Shared Database (PostgreSQL)        │
    └─────────────────────────────────────────────────┘
                              │
                              ▼
                    ┌─────────────────┐
                    │   RabbitMQ      │
                    └─────────────────┘
                              │
              ┌───────────────┼───────────────┐
              ▼               ▼               ▼
        ┌─────────┐     ┌─────────┐    ┌─────────┐
        │  Email  │     │  Push   │    │   SMS   │
        │ Worker  │     │ Worker  │    │ Worker  │
        └─────────┘     └─────────┘    └─────────┘
```

---

## 1. User Service Specification

**Base URL:** `http://user-service:5001` (or configured URL)

### Purpose
- Manages user accounts, authentication, and profiles
- Issues JWT tokens for authentication
- Provides user contact information

### Required Endpoints

#### 1.1 Authentication Endpoints

##### POST /v1/auth/register
Register a new user account.

**Request:**
```json
{
  "email": "user@example.com",
  "password": "SecurePass123!",
  "first_name": "John",
  "last_name": "Doe",
  "phone_number": "+1234567890"
}
```

**Response (201 Created):**
```json
{
  "success": true,
  "message": "User registered successfully",
  "data": {
    "user_id": "user_abc123",
    "email": "user@example.com",
    "email_verified": false,
    "created_at": "2025-01-09T10:00:00Z"
  }
}
```

---

##### POST /v1/auth/login
Authenticate user and return JWT token.

**Request:**
```json
{
  "email": "user@example.com",
  "password": "SecurePass123!"
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Login successful",
  "data": {
    "access_token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "refresh_token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "token_type": "Bearer",
    "expires_in": 3600,
    "user_id": "user_abc123",
    "email": "user@example.com"
  }
}
```

**JWT Claims Structure:**
```json
{
  "sub": "user_abc123",
  "user_id": "user_abc123",
  "email": "user@example.com",
  "role": "user",
  "iat": 1704801600,
  "exp": 1704805200,
  "iss": "user-service",
  "aud": "notification-gateway"
}
```

---

##### POST /v1/auth/refresh
Refresh an expired access token.

**Request:**
```json
{
  "refresh_token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "access_token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "expires_in": 3600
  }
}
```

---

##### POST /v1/auth/logout
Invalidate user session and tokens.

**Request Headers:**
```
Authorization: Bearer <access_token>
```

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Logged out successfully"
}
```

---

#### 1.2 User Profile Endpoints

##### GET /v1/users/{user_id}
Get user profile information.

**Request Headers:**
```
Authorization: Bearer <access_token>
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "user_id": "user_abc123",
    "email": "user@example.com",
    "first_name": "John",
    "last_name": "Doe",
    "phone_number": "+1234567890",
    "email_verified": true,
    "phone_verified": false,
    "is_active": true,
    "role": "user",
    "created_at": "2025-01-01T00:00:00Z",
    "updated_at": "2025-01-09T10:00:00Z"
  }
}
```

---

##### GET /v1/users/{user_id}/contact
**CRITICAL ENDPOINT** - Get user contact information for notifications.

**Request Headers:**
```
Authorization: Bearer <service_token>
X-Service-Name: notification-gateway
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "user_id": "user_abc123",
    "email": "user@example.com",
    "phone_number": "+1234567890",
    "push_token": "fcm_token_xyz",
    "prefers_email": true,
    "prefers_push": true,
    "prefers_sms": false,
    "is_active": true,
    "email_verified": true,
    "phone_verified": false,
    "push_token_last_updated": "2025-01-09T10:00:00Z"
  }
}
```

**Error Responses:**
- 404: User not found
- 401: Invalid or missing service token
- 503: Service unavailable

---

##### PUT /v1/users/{user_id}
Update user profile.

**Request Headers:**
```
Authorization: Bearer <access_token>
```

**Request:**
```json
{
  "first_name": "John",
  "last_name": "Doe",
  "phone_number": "+1234567890"
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Profile updated successfully",
  "data": {
    "user_id": "user_abc123",
    "updated_at": "2025-01-09T10:30:00Z"
  }
}
```

---

##### PUT /v1/users/{user_id}/preferences
Update notification preferences.

**Request Headers:**
```
Authorization: Bearer <access_token>
```

**Request:**
```json
{
  "prefers_email": true,
  "prefers_push": false,
  "prefers_sms": true
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Preferences updated successfully"
}
```

---

### Service-to-Service Authentication

UserService should support **two authentication modes**:

#### Mode 1: User JWT Token
- For user-initiated requests
- Token issued by UserService login endpoint
- Contains user claims (user_id, email, role)

#### Mode 2: Service Token (Mutual TLS or API Key)
- For service-to-service communication
- NotificationGateway uses this to fetch user contact info
- Should include `X-Service-Name` header for identification

**Option A: Shared Secret (Simple)**
```
Authorization: Bearer <shared_service_secret>
X-Service-Name: notification-gateway
```

**Option B: JWT Service Token (Recommended)**
UserService issues a long-lived JWT for NotificationGateway:
```json
{
  "sub": "service_notification_gateway",
  "service_name": "notification-gateway",
  "role": "service",
  "permissions": ["read:user_contact"],
  "exp": 1735689600
}
```

**Option C: Mutual TLS (Production)**
- Both services authenticate each other using SSL certificates
- No shared secrets in code

---

## 2. Template Service Specification

**Base URL:** `http://template-service:5002` (or configured URL)

### Purpose
- Manages notification templates (email, push, SMS)
- Renders templates with variables
- Supports multi-language templates

### Required Endpoints

#### 2.1 Template Management

##### GET /v1/templates
List all templates.

**Request Headers:**
```
Authorization: Bearer <access_token>
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": [
    {
      "template_key": "welcome_email",
      "name": "Welcome Email",
      "channel": "email",
      "subject": "Welcome to {{app_name}}!",
      "created_at": "2025-01-01T00:00:00Z"
    },
    {
      "template_key": "password_reset",
      "name": "Password Reset",
      "channel": "email",
      "subject": "Reset Your Password",
      "created_at": "2025-01-01T00:00:00Z"
    }
  ]
}
```

---

##### GET /v1/templates/{template_key}
Get template details.

**Request Headers:**
```
Authorization: Bearer <service_token>
X-Service-Name: notification-gateway
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "template_key": "welcome_email",
    "name": "Welcome Email",
    "channel": "email",
    "subject": "Welcome to {{app_name}}!",
    "body_html": "<html><body><h1>Hello {{name}}</h1><p>Welcome to {{app_name}}!</p></body></html>",
    "body_text": "Hello {{name}},\n\nWelcome to {{app_name}}!",
    "variables": ["name", "app_name", "verify_url"],
    "language": "en",
    "is_active": true,
    "created_at": "2025-01-01T00:00:00Z",
    "updated_at": "2025-01-09T10:00:00Z"
  }
}
```

---

##### POST /v1/templates
Create new template (Admin only).

**Request Headers:**
```
Authorization: Bearer <admin_token>
Content-Type: application/json
```

**Request:**
```json
{
  "template_key": "welcome_email",
  "name": "Welcome Email",
  "channel": "email",
  "subject": "Welcome to {{app_name}}!",
  "body_html": "<html><body><h1>Hello {{name}}</h1></body></html>",
  "body_text": "Hello {{name}},\n\nWelcome!",
  "variables": ["name", "app_name"],
  "language": "en"
}
```

**Response (201 Created):**
```json
{
  "success": true,
  "message": "Template created successfully",
  "data": {
    "template_key": "welcome_email",
    "created_at": "2025-01-09T10:00:00Z"
  }
}
```

---

##### POST /v1/templates/{template_key}/render
Render template with variables.

**Request Headers:**
```
Authorization: Bearer <service_token>
X-Service-Name: notification-gateway
Content-Type: application/json
```

**Request:**
```json
{
  "variables": {
    "name": "John Doe",
    "app_name": "MyApp",
    "verify_url": "https://myapp.com/verify?token=xyz"
  }
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "template_key": "welcome_email",
    "channel": "email",
    "subject": "Welcome to MyApp!",
    "body_html": "<html><body><h1>Hello John Doe</h1><p>Welcome to MyApp!</p></body></html>",
    "body_text": "Hello John Doe,\n\nWelcome to MyApp!"
  }
}
```

---

### Service-to-Service Authentication

Same as UserService - use service tokens for NotificationGateway to fetch templates.

---

## 3. Notification Gateway (Current Service)

**Base URL:** `http://notification-gateway:5132`

### Purpose
- Entry point for all notification requests
- Routes notifications to appropriate queues
- Tracks notification status
- Enforces idempotency

### Provided Endpoints

#### 3.1 Notification Endpoints

##### POST /v1/notifications
Create and queue notification.

**Request Headers:**
```
Authorization: Bearer <user_token>
Content-Type: application/json
```

**Request:**
```json
{
  "user_id": "user_abc123",
  "template_key": "welcome_email",
  "channel": "email",
  "variables": {
    "name": "John Doe",
    "app_name": "MyApp"
  },
  "idempotency_key": "req_unique_123"
}
```

**Response (202 Accepted):**
```json
{
  "success": true,
  "message": "Notification queued successfully",
  "data": {
    "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
    "user_id": "user_abc123",
    "template_key": "welcome_email",
    "channel": "email",
    "status": "queued",
    "created_at": "2025-01-09T10:00:00Z",
    "correlation_id": "trace_abc123"
  }
}
```

---

##### GET /v1/notifications/{id}
Get notification status.

**Request Headers:**
```
Authorization: Bearer <user_token>
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "id": "01234567-89ab-cdef-0123-456789abcdef",
    "user_id": "user_abc123",
    "template_key": "welcome_email",
    "channel": "email",
    "status": "delivered",
    "retry_count": 0,
    "created_at": "2025-01-09T10:00:00Z",
    "updated_at": "2025-01-09T10:00:15Z"
  }
}
```

---

##### GET /v1/notifications/user/{user_id}
Get user's notification history.

**Request Headers:**
```
Authorization: Bearer <user_token>
```

**Query Parameters:**
- `page` (default: 1)
- `page_size` (default: 20, max: 100)

**Response (200 OK):**
```json
{
  "success": true,
  "data": [
    {
      "id": "01234567-89ab-cdef-0123-456789abcdef",
      "template_key": "welcome_email",
      "channel": "email",
      "status": "delivered",
      "created_at": "2025-01-09T10:00:00Z"
    }
  ],
  "meta": {
    "total": 15,
    "limit": 20,
    "page": 1,
    "total_pages": 1,
    "has_next": false,
    "has_previous": false
  }
}
```

---

## 4. Worker Services (Email, Push, SMS)

**Purpose:** Consume messages from RabbitMQ and send notifications.

### RabbitMQ Message Contract

#### Queue Names:
- `email.queue` - Email notifications
- `push.queue` - Push notifications
- `sms.queue` - SMS notifications

#### Message Format:
```json
{
  "trace_id": "trace_abc123",
  "user_id": "user_abc123",
  "template_key": "welcome_email",
  "channel": "email",
  "variables": {
    "name": "John Doe",
    "app_name": "MyApp"
  },
  "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
  "created_at": "2025-01-09T10:00:00Z"
}
```

#### Message Headers:
```
X-Trace-Id: trace_abc123
X-Notification-Id: 01234567-89ab-cdef-0123-456789abcdef
X-Notification-Type: email
X-Retry-Count: 0
```

---

### Worker Service Requirements

Each worker must:

1. **Consume messages from their queue**
2. **Fetch user contact info** from UserService (using service token)
3. **Fetch and render template** from TemplateService
4. **Send notification** via provider (SendGrid, FCM, Twilio)
5. **Update notification status** in database:
   - `pending` → `processing` → `sent` → `delivered`
   - Or `failed` if error occurs
6. **Implement retry logic** with exponential backoff
7. **Dead letter queue** for permanently failed messages

---

## Authentication Flow Summary

### 1. User Authentication Flow
```
┌──────┐                    ┌──────────────┐
│ User │                    │ UserService  │
└───┬──┘                    └──────┬───────┘
    │                              │
    │  POST /v1/auth/login         │
    │─────────────────────────────>│
    │  (email, password)           │
    │                              │
    │  200 OK (JWT Token)          │
    │<─────────────────────────────│
    │                              │
    │                              │
    │  POST /v1/notifications      │
    │─────────────────────────────>│ NotificationGateway
    │  Authorization: Bearer token │
    │                              │
```

### 2. Service-to-Service Authentication Flow
```
┌──────────────────────┐            ┌──────────────┐
│ NotificationGateway  │            │ UserService  │
└──────────┬───────────┘            └──────┬───────┘
           │                               │
           │  GET /v1/users/{id}/contact   │
           │──────────────────────────────>│
           │  Authorization: Bearer        │
           │    <service_token>            │
           │  X-Service-Name:              │
           │    notification-gateway       │
           │                               │
           │  200 OK (user contact)        │
           │<──────────────────────────────│
           │                               │
```

---

## Configuration Requirements

### User Service

**appsettings.json:**
```json
{
  "Jwt": {
    "SecretKey": "shared-secret-key-min-32-chars",
    "Issuer": "user-service",
    "Audience": "notification-gateway",
    "ExpiresInMinutes": 60
  },
  "ServiceTokens": {
    "NotificationGateway": "service-token-for-notification-gateway"
  }
}
```

### Template Service

**appsettings.json:**
```json
{
  "Jwt": {
    "SecretKey": "shared-secret-key-min-32-chars",
    "Issuer": "user-service",
    "ValidIssuers": ["user-service"]
  },
  "ServiceTokens": {
    "NotificationGateway": "service-token-for-notification-gateway"
  }
}
```

### Notification Gateway

**appsettings.json:**
```json
{
  "Jwt": {
    "SecretKey": "shared-secret-key-min-32-chars",
    "Issuer": "user-service",
    "Audience": "notification-gateway"
  },
  "Services": {
    "UserService": {
      "BaseUrl": "http://user-service:5001",
      "ServiceToken": "service-token-for-notification-gateway",
      "Timeout": 10
    },
    "TemplateService": {
      "BaseUrl": "http://template-service:5002",
      "ServiceToken": "service-token-for-notification-gateway",
      "Timeout": 10
    }
  }
}
```

---

## Security Best Practices

1. **Use HTTPS in production** - All services must use TLS
2. **Rotate secrets regularly** - JWT keys, service tokens
3. **Implement rate limiting** - Prevent abuse
4. **Validate all inputs** - Prevent injection attacks
5. **Use short-lived tokens** - User tokens expire in 1 hour
6. **Implement refresh tokens** - For seamless user experience
7. **Log authentication failures** - For security monitoring
8. **Use different keys per environment** - Dev, Staging, Production

---

## Error Handling Standards

All services should return consistent error responses:

```json
{
  "success": false,
  "message": "Human-readable error message",
  "error": "error_code",
  "details": "Additional error information (optional)"
}
```

### Standard Error Codes:
- `unauthorized` - Missing or invalid authentication
- `forbidden` - Insufficient permissions
- `validation_error` - Invalid request data
- `not_found` - Resource not found
- `conflict` - Resource already exists
- `rate_limit_exceeded` - Too many requests
- `service_unavailable` - Service temporarily down
- `internal_server_error` - Unexpected error

---

## Testing Checklist

### User Service:
- [ ] User registration works
- [ ] Login returns valid JWT token
- [ ] Token validation works
- [ ] Service token authentication works
- [ ] User contact endpoint returns correct data
- [ ] Unauthorized requests are rejected

### Template Service:
- [ ] Templates can be created
- [ ] Templates can be fetched
- [ ] Template rendering works with variables
- [ ] Service token authentication works
- [ ] Invalid template keys return 404

### Notification Gateway:
- [ ] User tokens are validated
- [ ] Notifications are queued successfully
- [ ] Idempotency prevents duplicates
- [ ] Circuit breaker protects from service failures
- [ ] Status tracking works correctly
- [ ] Users can only access their own notifications

### Workers:
- [ ] Messages are consumed from queues
- [ ] User contact info is fetched correctly
- [ ] Templates are rendered correctly
- [ ] Notifications are sent successfully
- [ ] Status updates are written to database
- [ ] Failed messages go to dead letter queue

---

## Deployment Considerations

1. **Environment Variables:** Use environment variables for secrets
2. **Service Discovery:** Use Kubernetes DNS or Consul for service URLs
3. **Health Checks:** All services must expose `/health` endpoints
4. **Monitoring:** Use Prometheus + Grafana for metrics
5. **Logging:** Centralized logging with ELK or Loki
6. **Secrets Management:** Use Vault or Kubernetes Secrets
7. **Database Migrations:** Run automatically on startup
8. **Graceful Shutdown:** Handle SIGTERM properly

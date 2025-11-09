# Email Service Specification

## Overview

The **Email Service** is a worker microservice responsible for consuming email notification messages from RabbitMQ, rendering templates, and sending emails via SMTP or email service providers (SendGrid, Mailgun, etc.).

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    EMAIL SERVICE                             │
│                    (Port 5003)                               │
│                                                              │
│  ┌────────────────────────────────────────────────────────┐ │
│  │         RabbitMQ Consumer (Background Service)         │ │
│  │  • Consumes from: email.queue                          │ │
│  │  • Prefetch Count: 10                                  │ │
│  │  • Auto-Retry: Exponential backoff                     │ │
│  └────────────────────────────────────────────────────────┘ │
│                           │                                  │
│                           ▼                                  │
│  ┌────────────────────────────────────────────────────────┐ │
│  │              Email Processing Pipeline                  │ │
│  │  1. Validate message                                   │ │
│  │  2. Fetch user contact (UserService)                   │ │
│  │  3. Fetch & render template (TemplateService)          │ │
│  │  4. Send email (SMTP/SendGrid)                         │ │
│  │  5. Update status (Database)                           │ │
│  │  6. Handle delivery callbacks                          │ │
│  └────────────────────────────────────────────────────────┘ │
│                           │                                  │
│  ┌────────────────────────────────────────────────────────┐ │
│  │              Health & Admin Endpoints                   │ │
│  │  • GET  /health                                        │ │
│  │  • GET  /api/v1/email/status/{id}                      │ │
│  │  • POST /api/v1/email/webhooks/sendgrid                │ │
│  │  • POST /api/v1/email/webhooks/mailgun                 │ │
│  └────────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────────┘
         │                    │                    │
         │ REST               │ REST               │ SMTP/API
         ▼                    ▼                    ▼
  ┌──────────────┐   ┌──────────────┐   ┌──────────────────┐
  │ UserService  │   │  Template    │   │  Email Provider  │
  │ (Port 5001)  │   │  Service     │   │  (SendGrid/SMTP) │
  └──────────────┘   │ (Port 5002)  │   └──────────────────┘
         │            └──────────────┘            │
         │                                        │
         └──────────┬────────────────────────────┘
                    │
                    ▼
         ┌──────────────────────┐
         │   PostgreSQL DB      │
         │ (notification_records)│
         └──────────────────────┘
```

---

## 1. Message Queue Consumer

### Queue Configuration

**Queue Name:** `email.queue`

**Binding:**
- Exchange: `notifications.direct`
- Routing Key: `email.queue`
- Exchange Type: `direct`

**Consumer Settings:**
- Prefetch Count: `10` (process 10 messages concurrently)
- Auto-Ack: `false` (manual acknowledgment)
- Retry Policy: Exponential backoff (1s, 3s, 7s, 15s, 30s)
- Dead Letter Queue: `failed.queue`

### Message Contract

The Email Service consumes messages published by the NotificationGateway.

**Message Body:**
```json
{
  "trace_id": "0HMVQ9J8F3G4T:00000001",
  "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
  "user_id": "user_abc123",
  "template_key": "welcome_email",
  "variables": {
    "name": "John Doe",
    "app_name": "MyApp",
    "verification_url": "https://myapp.com/verify?token=xyz"
  },
  "notification_type": "email",
  "created_at": "2025-11-09T10:00:00Z"
}
```

**Message Headers:**
```
X-Trace-Id: 0HMVQ9J8F3G4T:00000001
X-Notification-Id: 01234567-89ab-cdef-0123-456789abcdef
X-Notification-Type: email
X-Retry-Count: 0
```

---

## 2. External Service Integrations

### 2.1 User Service Integration

**Purpose:** Fetch user's email address and contact information.

#### GET /v1/users/{user_id}/contact

**Request:**
```http
GET /v1/users/{user_id}/contact HTTP/1.1
Host: user-service:5001
Authorization: Bearer <service_token>
X-Service-Name: email-service
X-Trace-Id: 0HMVQ9J8F3G4T:00000001
Accept: application/json
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "user_id": "user_abc123",
    "email": "john.doe@example.com",
    "first_name": "John",
    "last_name": "Doe",
    "phone_number": "+1234567890",
    "push_token": "fcm_token_xyz",
    "prefers_email": true,
    "prefers_push": false,
    "prefers_sms": false,
    "email_verified": true,
    "created_at": "2025-01-01T00:00:00Z"
  }
}
```

**Error Handling:**
- `404 Not Found`: User does not exist → Mark notification as failed
- `500 Internal Server Error`: Retry with exponential backoff
- `503 Service Unavailable`: Circuit breaker opens, retry later

---

### 2.2 Template Service Integration

**Purpose:** Fetch email template and render with variables.

#### GET /v1/templates/{template_key}

**Request:**
```http
GET /v1/templates/welcome_email HTTP/1.1
Host: template-service:5002
Authorization: Bearer <service_token>
X-Service-Name: email-service
X-Trace-Id: 0HMVQ9J8F3G4T:00000001
Accept: application/json
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "template_key": "welcome_email",
    "template_type": "email",
    "subject": "Welcome to {{app_name}}!",
    "body_html": "<h1>Hello {{name}}</h1><p>Welcome to {{app_name}}!</p>",
    "body_text": "Hello {{name}}, Welcome to {{app_name}}!",
    "from_email": "noreply@myapp.com",
    "from_name": "MyApp Team",
    "language": "en",
    "version": 1,
    "created_at": "2025-01-01T00:00:00Z"
  }
}
```

**Error Handling:**
- `404 Not Found`: Template doesn't exist → Mark notification as failed
- `500 Internal Server Error`: Retry with exponential backoff

**Template Rendering:**
The Email Service must render the template by replacing variables:
- Input: `"Hello {{name}}"` + `{ "name": "John" }`
- Output: `"Hello John"`

**Rendering Engine Options:**
- **Handlebars.NET** (recommended)
- **Scriban**
- **Simple string replacement** (for basic cases)

---

### 2.3 Email Provider Integration

The Email Service supports multiple email providers.

#### Option A: SendGrid API

**Purpose:** Send emails via SendGrid API.

**Request:**
```http
POST https://api.sendgrid.com/v3/mail/send HTTP/1.1
Authorization: Bearer <sendgrid_api_key>
Content-Type: application/json

{
  "personalizations": [
    {
      "to": [
        {
          "email": "john.doe@example.com",
          "name": "John Doe"
        }
      ],
      "subject": "Welcome to MyApp!",
      "custom_args": {
        "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
        "trace_id": "0HMVQ9J8F3G4T:00000001"
      }
    }
  ],
  "from": {
    "email": "noreply@myapp.com",
    "name": "MyApp Team"
  },
  "content": [
    {
      "type": "text/plain",
      "value": "Hello John, Welcome to MyApp!"
    },
    {
      "type": "text/html",
      "value": "<h1>Hello John</h1><p>Welcome to MyApp!</p>"
    }
  ],
  "tracking_settings": {
    "click_tracking": {
      "enable": true
    },
    "open_tracking": {
      "enable": true
    }
  }
}
```

**Response (202 Accepted):**
```json
{
  "message_id": "abc123xyz.filter0001.12345.sendgrid.net"
}
```

---

#### Option B: SMTP (Gmail, Office365, etc.)

**Configuration:**
```json
{
  "Smtp": {
    "Host": "smtp.gmail.com",
    "Port": 587,
    "Username": "noreply@myapp.com",
    "Password": "<app_password>",
    "EnableSsl": true,
    "FromEmail": "noreply@myapp.com",
    "FromName": "MyApp Team"
  }
}
```

**Implementation:**
```csharp
var message = new MimeMessage();
message.From.Add(new MailboxAddress("MyApp Team", "noreply@myapp.com"));
message.To.Add(new MailboxAddress("John Doe", "john.doe@example.com"));
message.Subject = "Welcome to MyApp!";

var builder = new BodyBuilder
{
    TextBody = "Hello John, Welcome to MyApp!",
    HtmlBody = "<h1>Hello John</h1><p>Welcome to MyApp!</p>"
};

message.Body = builder.ToMessageBody();

using var client = new SmtpClient();
await client.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
await client.AuthenticateAsync("noreply@myapp.com", "<app_password>");
await client.SendAsync(message);
await client.DisconnectAsync(true);
```

---

#### Option C: Mailgun API

**Request:**
```http
POST https://api.mailgun.net/v3/{domain}/messages HTTP/1.1
Authorization: Basic {base64_encoded_api_key}
Content-Type: application/x-www-form-urlencoded

from=MyApp Team <noreply@myapp.com>
to=john.doe@example.com
subject=Welcome to MyApp!
text=Hello John, Welcome to MyApp!
html=<h1>Hello John</h1><p>Welcome to MyApp!</p>
o:tag=welcome_email
o:tracking=yes
v:notification_id=01234567-89ab-cdef-0123-456789abcdef
v:trace_id=0HMVQ9J8F3G4T:00000001
```

**Response (200 OK):**
```json
{
  "id": "<20250109100000.1.ABC123@mg.myapp.com>",
  "message": "Queued. Thank you."
}
```

---

## 3. REST API Endpoints

The Email Service exposes administrative and webhook endpoints.

### 3.1 Health Check

#### GET /health

**Purpose:** Check service health for monitoring and load balancers.

**Request:**
```http
GET /health HTTP/1.1
Host: email-service:5003
```

**Response (200 OK):**
```json
{
  "status": "Healthy",
  "checks": {
    "self": "Healthy",
    "database": "Healthy",
    "rabbitmq": "Healthy",
    "email_provider": "Healthy"
  },
  "total_duration": "00:00:00.0234567"
}
```

**Response (503 Service Unavailable):**
```json
{
  "status": "Unhealthy",
  "checks": {
    "self": "Healthy",
    "database": "Healthy",
    "rabbitmq": "Unhealthy",
    "email_provider": "Degraded"
  },
  "total_duration": "00:00:00.0234567"
}
```

---

### 3.2 Get Email Status

#### GET /api/v1/email/status/{notification_id}

**Purpose:** Check the status of a specific email notification (for internal/admin use).

**Request:**
```http
GET /api/v1/email/status/01234567-89ab-cdef-0123-456789abcdef HTTP/1.1
Host: email-service:5003
Authorization: Bearer <service_token>
X-Service-Name: notification-gateway
```

**Response (200 OK):**
```json
{
  "success": true,
  "data": {
    "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
    "trace_id": "0HMVQ9J8F3G4T:00000001",
    "user_id": "user_abc123",
    "email": "john.doe@example.com",
    "template_key": "welcome_email",
    "status": "delivered",
    "provider": "sendgrid",
    "provider_message_id": "abc123xyz.filter0001.12345.sendgrid.net",
    "sent_at": "2025-11-09T10:00:05Z",
    "delivered_at": "2025-11-09T10:00:10Z",
    "opened_at": "2025-11-09T10:15:00Z",
    "clicked_at": "2025-11-09T10:16:00Z",
    "retry_count": 0,
    "error_message": null,
    "created_at": "2025-11-09T10:00:00Z",
    "updated_at": "2025-11-09T10:16:00Z"
  }
}
```

**Response (404 Not Found):**
```json
{
  "success": false,
  "message": "Email notification not found.",
  "error": "not_found"
}
```

---

### 3.3 SendGrid Webhook

#### POST /api/v1/email/webhooks/sendgrid

**Purpose:** Receive delivery events from SendGrid (delivered, bounced, opened, clicked).

**Request:**
```http
POST /api/v1/email/webhooks/sendgrid HTTP/1.1
Host: email-service:5003
Content-Type: application/json
X-Twilio-Email-Event-Webhook-Signature: <signature>
X-Twilio-Email-Event-Webhook-Timestamp: 1704801600

[
  {
    "event": "delivered",
    "email": "john.doe@example.com",
    "timestamp": 1704801610,
    "smtp-id": "<abc123xyz@sendgrid.net>",
    "sg_message_id": "abc123xyz.filter0001.12345.sendgrid.net",
    "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
    "trace_id": "0HMVQ9J8F3G4T:00000001"
  },
  {
    "event": "open",
    "email": "john.doe@example.com",
    "timestamp": 1704802500,
    "sg_message_id": "abc123xyz.filter0001.12345.sendgrid.net",
    "notification_id": "01234567-89ab-cdef-0123-456789abcdef",
    "useragent": "Mozilla/5.0...",
    "ip": "192.168.1.1"
  },
  {
    "event": "bounce",
    "email": "invalid@example.com",
    "timestamp": 1704801620,
    "sg_message_id": "def456uvw.filter0002.54321.sendgrid.net",
    "reason": "550 5.1.1 User unknown",
    "status": "5.1.1",
    "type": "bounce"
  }
]
```

**Response (200 OK):**
```json
{
  "success": true,
  "processed": 3
}
```

**Webhook Events:**
- `delivered`: Email successfully delivered
- `bounce`: Email bounced (hard/soft)
- `dropped`: Email dropped by SendGrid
- `deferred`: Temporary delivery failure
- `open`: Email opened by recipient
- `click`: Link clicked in email
- `spam_report`: Marked as spam
- `unsubscribe`: User unsubscribed

**Action on Events:**
- `delivered`: Update status to "delivered"
- `bounce`: Update status to "failed", log reason
- `open`: Update opened_at timestamp
- `click`: Update clicked_at timestamp

---

### 3.4 Mailgun Webhook

#### POST /api/v1/email/webhooks/mailgun

**Purpose:** Receive delivery events from Mailgun.

**Request:**
```http
POST /api/v1/email/webhooks/mailgun HTTP/1.1
Host: email-service:5003
Content-Type: application/x-www-form-urlencoded

signature=abc123...
token=xyz789...
timestamp=1704801600
event=delivered
recipient=john.doe@example.com
domain=mg.myapp.com
message-id=<20250109100000.1.ABC123@mg.myapp.com>
notification-id=01234567-89ab-cdef-0123-456789abcdef
trace-id=0HMVQ9J8F3G4T:00000001
```

**Response (200 OK):**
```json
{
  "success": true
}
```

**Webhook Events:**
- `delivered`: Email delivered
- `failed`: Permanent failure
- `opened`: Email opened
- `clicked`: Link clicked
- `complained`: Spam complaint

---

## 4. Database Schema

The Email Service updates the shared `notification_records` table.

### Table: notification_records

```sql
CREATE TABLE notification_records (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id VARCHAR(255) NOT NULL,
    template_key VARCHAR(255) NOT NULL,
    channel VARCHAR(50) NOT NULL,
    status VARCHAR(50) NOT NULL,
    recipient_email VARCHAR(255),
    recipient_phone VARCHAR(50),
    provider VARCHAR(50),
    provider_message_id TEXT,
    retry_count INT DEFAULT 0,
    error_message TEXT,
    variables JSONB,
    idempotency_key VARCHAR(255),
    trace_id VARCHAR(255),
    sent_at TIMESTAMP,
    delivered_at TIMESTAMP,
    opened_at TIMESTAMP,
    clicked_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT NOW(),
    updated_at TIMESTAMP DEFAULT NOW(),
    INDEX idx_user_id (user_id),
    INDEX idx_status (status),
    INDEX idx_trace_id (trace_id),
    INDEX idx_idempotency_key (idempotency_key),
    INDEX idx_created_at (created_at)
);
```

### Status Flow

```
pending → processing → sent → delivered
                         ↓
                      failed
```

- **pending**: Initial state (created by NotificationGateway)
- **queued**: Message in RabbitMQ (set by NotificationGateway)
- **processing**: Email Service is processing
- **sent**: Email sent to provider
- **delivered**: Provider confirmed delivery
- **failed**: Permanent failure
- **bounced**: Email bounced

---

## 5. Processing Pipeline

### Message Processing Steps

```
1. RECEIVE MESSAGE from email.queue
   ↓
2. UPDATE STATUS → "processing"
   ↓
3. FETCH USER CONTACT from UserService
   ↓ (if fails → retry or fail)
4. FETCH TEMPLATE from TemplateService
   ↓ (if fails → retry or fail)
5. RENDER TEMPLATE with variables
   ↓
6. SEND EMAIL via provider (SendGrid/SMTP)
   ↓ (if fails → retry)
7. UPDATE STATUS → "sent"
   ↓
8. STORE provider_message_id
   ↓
9. ACK MESSAGE to RabbitMQ
   ↓
10. WAIT FOR WEBHOOK (delivered/bounced/opened)
    ↓
11. UPDATE STATUS → "delivered" / "failed"
```

### Retry Logic

**Exponential Backoff:**
- Attempt 1: Immediate
- Attempt 2: Wait 1 second
- Attempt 3: Wait 3 seconds
- Attempt 4: Wait 7 seconds
- Attempt 5: Wait 15 seconds
- Attempt 6: Wait 30 seconds

**After 6 failures:**
- Message moves to `failed.queue` (Dead Letter Queue)
- Status updated to "failed"
- Error logged

**Retriable Errors:**
- Network timeouts
- 5xx errors from external services
- Temporary SMTP errors (4xx)

**Non-Retriable Errors:**
- Invalid email address
- Template not found
- User not found

---

## 6. Configuration

### appsettings.json

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=notifications;Username=postgres;Password=password"
  },
  "RabbitMQ": {
    "Enabled": true,
    "Host": "localhost",
    "Port": 5672,
    "VirtualHost": "/",
    "Username": "guest",
    "Password": "guest",
    "QueueName": "email.queue",
    "PrefetchCount": 10,
    "RetryCount": 6
  },
  "Services": {
    "UserService": {
      "BaseUrl": "http://localhost:5001",
      "ServiceToken": "email-service-token-abc123",
      "Timeout": 10
    },
    "TemplateService": {
      "BaseUrl": "http://localhost:5002",
      "ServiceToken": "email-service-token-abc123",
      "Timeout": 10
    }
  },
  "Email": {
    "Provider": "SendGrid",
    "SendGrid": {
      "ApiKey": "SG.abc123...",
      "FromEmail": "noreply@myapp.com",
      "FromName": "MyApp Team",
      "EnableTracking": true
    },
    "Smtp": {
      "Host": "smtp.gmail.com",
      "Port": 587,
      "Username": "noreply@myapp.com",
      "Password": "app_password_here",
      "EnableSsl": true,
      "FromEmail": "noreply@myapp.com",
      "FromName": "MyApp Team"
    },
    "Mailgun": {
      "ApiKey": "key-abc123...",
      "Domain": "mg.myapp.com",
      "FromEmail": "noreply@myapp.com",
      "FromName": "MyApp Team"
    }
  },
  "CircuitBreaker": {
    "FailureThreshold": 5,
    "SuccessThreshold": 2,
    "Timeout": 30
  }
}
```

---

## 7. Security

### Service-to-Service Authentication

**Outgoing Requests (Email Service → UserService/TemplateService):**
```http
Authorization: Bearer <service_token>
X-Service-Name: email-service
```

**Incoming Webhook Requests:**
- **SendGrid**: Verify `X-Twilio-Email-Event-Webhook-Signature`
- **Mailgun**: Verify `signature` and `timestamp`

### Webhook Signature Verification

**SendGrid:**
```csharp
var publicKey = "..."; // From SendGrid dashboard
var payload = await Request.Body.ReadAsStringAsync();
var signature = Request.Headers["X-Twilio-Email-Event-Webhook-Signature"];
var timestamp = Request.Headers["X-Twilio-Email-Event-Webhook-Timestamp"];

var isValid = VerifySendGridSignature(publicKey, payload, signature, timestamp);
```

**Mailgun:**
```csharp
var apiKey = "key-abc123...";
var timestamp = Request.Form["timestamp"];
var token = Request.Form["token"];
var signature = Request.Form["signature"];

var data = $"{timestamp}{token}";
var expectedSignature = ComputeHmacSha256(data, apiKey);
var isValid = signature == expectedSignature;
```

---

## 8. Error Handling

### Standard Error Response

```json
{
  "success": false,
  "message": "Human-readable error message",
  "error": "error_code",
  "details": "Additional error information"
}
```

### Error Codes

- `user_not_found`: User does not exist
- `template_not_found`: Template does not exist
- `invalid_email`: Email address is invalid
- `provider_error`: Email provider error
- `rate_limit_exceeded`: Too many emails sent
- `service_unavailable`: External service down
- `internal_server_error`: Unexpected error

---

## 9. Monitoring & Logging

### Structured Logging

```csharp
_logger.LogInformation(
    "Processing email notification. NotificationId: {NotificationId}, UserId: {UserId}, TraceId: {TraceId}",
    notificationId, userId, traceId);

_logger.LogError(ex,
    "Failed to send email. NotificationId: {NotificationId}, Provider: {Provider}, Error: {Error}",
    notificationId, provider, ex.Message);
```

### Metrics to Track

- **Messages Processed**: Count of messages consumed
- **Emails Sent**: Count of emails sent successfully
- **Failed Emails**: Count of permanent failures
- **Retry Count**: Average retry attempts
- **Processing Time**: Average time to process message
- **Provider Response Time**: Average API response time
- **Delivery Rate**: % of emails delivered
- **Open Rate**: % of emails opened
- **Click Rate**: % of emails clicked
- **Bounce Rate**: % of emails bounced

---

## 10. Testing Checklist

### Unit Tests
- [ ] Template rendering with variables
- [ ] Email address validation
- [ ] Retry logic with exponential backoff
- [ ] Circuit breaker triggers correctly
- [ ] Webhook signature verification

### Integration Tests
- [ ] Consume messages from RabbitMQ
- [ ] Fetch user contact from UserService
- [ ] Fetch template from TemplateService
- [ ] Send email via SendGrid/SMTP
- [ ] Update database status correctly
- [ ] Handle webhook callbacks
- [ ] Dead letter queue for failed messages

### Manual Tests
- [ ] Send welcome email
- [ ] Send verification email
- [ ] Test email with attachments (if supported)
- [ ] Test HTML and plain text rendering
- [ ] Test bounce handling
- [ ] Test unsubscribe flow

---

## 11. Deployment

### Environment Variables

```bash
ASPNETCORE_ENVIRONMENT=Production
CONNECTIONSTRINGS__DEFAULTCONNECTION=Host=db;Database=notifications;Username=postgres;Password=***
RABBITMQ__HOST=rabbitmq
RABBITMQ__USERNAME=guest
RABBITMQ__PASSWORD=***
EMAIL__PROVIDER=SendGrid
EMAIL__SENDGRID__APIKEY=SG.***
SERVICES__USERSERVICE__SERVICETOKEN=***
SERVICES__TEMPLATESERVICE__SERVICETOKEN=***
```

### Docker Compose

```yaml
services:
  email-service:
    build: ./EmailService
    ports:
      - "5003:5003"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - CONNECTIONSTRINGS__DEFAULTCONNECTION=Host=db;Database=notifications;Username=postgres;Password=postgres
      - RABBITMQ__HOST=rabbitmq
      - EMAIL__PROVIDER=SendGrid
      - EMAIL__SENDGRID__APIKEY=${SENDGRID_API_KEY}
    depends_on:
      - rabbitmq
      - db
      - user-service
      - template-service
    restart: unless-stopped
```

### Health Check Configuration

```bash
# Kubernetes liveness probe
livenessProbe:
  httpGet:
    path: /health
    port: 5003
  initialDelaySeconds: 30
  periodSeconds: 10

# Kubernetes readiness probe
readinessProbe:
  httpGet:
    path: /health
    port: 5003
  initialDelaySeconds: 10
  periodSeconds: 5
```

---

## Summary

The Email Service is a **background worker** that:

1. ✅ **Consumes** messages from `email.queue`
2. ✅ **Fetches** user contact from UserService
3. ✅ **Fetches** template from TemplateService
4. ✅ **Renders** template with variables
5. ✅ **Sends** email via SendGrid/SMTP/Mailgun
6. ✅ **Updates** status in database
7. ✅ **Handles** webhooks for delivery confirmation
8. ✅ **Retries** failed messages with exponential backoff
9. ✅ **Monitors** health and metrics

**No direct HTTP communication with NotificationGateway** - all communication is via RabbitMQ!

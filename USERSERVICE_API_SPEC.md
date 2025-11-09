# UserService API Specification for NotificationGateway Integration

## Overview
This document defines the API contract between the **NotificationGateway** and the **UserService** for effective communication with low latency and high reliability.

---

## Critical Requirements

### 1. Performance Requirements
- **Response Time**: < 100ms (P95)
- **Timeout**: 10 seconds (configurable)
- **Throughput**: Must handle 1,000+ requests/minute
- **Availability**: 99.5% uptime minimum

### 2. Communication Pattern
- **Protocol**: HTTP/REST (Synchronous)
- **Data Format**: JSON with `camelCase` naming convention
- **Authentication**: JWT Bearer Token (when enabled)
- **Correlation**: X-Trace-Id header for distributed tracing

---

## Required Endpoint

### GET /v1/users/{user_id}/contact

**Purpose**: Retrieve user contact information and notification preferences

#### Request

**URL Pattern**
```
GET /v1/users/{user_id}/contact
```

**Path Parameters**
| Parameter | Type   | Required | Description              |
|-----------|--------|----------|--------------------------|
| user_id   | string | Yes      | Unique user identifier   |

**Headers**
| Header        | Type   | Required | Description                           |
|---------------|--------|----------|---------------------------------------|
| Authorization | string | No*      | JWT Bearer token (when auth enabled)  |
| X-Trace-Id    | string | Yes      | Correlation ID for distributed tracing|
| Accept        | string | No       | application/json (default)            |

*Required in production when authentication is enabled

#### Response

**Success Response (200 OK)**
```json
{
  "success": true,
  "message": "User contact retrieved successfully",
  "data": {
    "user_id": "user_123",
    "email": "john.doe@example.com",
    "push_token": "fcm_token_abc123xyz",
    "prefers_email": true,
    "prefers_push": true,
    "phone_number": "+1234567890",
    "prefers_sms": false,
    "is_active": true,
    "email_verified": true,
    "push_token_last_updated": "2025-01-09T10:30:00Z"
  }
}
```

**Response Schema**
```typescript
interface UserContactResponse {
  success: boolean;
  message: string;
  data: {
    user_id: string;              // Required: User identifier
    email?: string;               // Optional: User email address
    push_token?: string;          // Optional: FCM/APNS device token
    phone_number?: string;        // Optional: User phone number
    prefers_email: boolean;       // Required: Email notification preference
    prefers_push: boolean;        // Required: Push notification preference
    prefers_sms: boolean;         // Required: SMS notification preference
    is_active: boolean;           // Required: Account active status
    email_verified: boolean;      // Required: Email verification status
    push_token_last_updated?: string; // Optional: Last push token update timestamp
  };
}
```

**Minimum Required Fields** (for NotificationGateway to function):
```json
{
  "success": true,
  "data": {
    "user_id": "user_123",
    "email": "john@example.com",
    "push_token": "token_xyz",
    "prefers_email": true,
    "prefers_push": true
  }
}
```

#### Error Responses

**User Not Found (404)**
```json
{
  "success": false,
  "message": "User not found",
  "error": "user_not_found",
  "data": null
}
```

**Invalid User ID (400)**
```json
{
  "success": false,
  "message": "Invalid user ID format",
  "error": "validation_error",
  "data": null
}
```

**Unauthorized (401)** - When authentication is enabled
```json
{
  "success": false,
  "message": "Authentication required",
  "error": "unauthorized",
  "data": null
}
```

**Service Unavailable (503)**
```json
{
  "success": false,
  "message": "User service temporarily unavailable",
  "error": "service_unavailable",
  "data": null
}
```

**Internal Server Error (500)**
```json
{
  "success": false,
  "message": "An error occurred while processing your request",
  "error": "internal_server_error",
  "data": null
}
```

---

## Optimization Strategies

### 1. Caching (Highly Recommended)

**Gateway-Side Caching**
- Cache user contact data for 5-15 minutes
- Use Redis for distributed caching
- Cache key pattern: `user:contact:{user_id}`
- Implement cache-aside pattern

**Example Cache Implementation**:
```csharp
// In NotificationGateway
var cacheKey = $"user:contact:{userId}";
var cached = await _cache.GetAsync<UserContactDto>(cacheKey);

if (cached != null)
{
    return cached;
}

var userContact = await CallUserServiceAsync(userId);
await _cache.SetAsync(cacheKey, userContact, TimeSpan.FromMinutes(10));
```

**UserService-Side**
- Add `Cache-Control` headers to responses
- Example: `Cache-Control: private, max-age=600` (10 minutes)
- Add `ETag` for conditional requests (optional)

### 2. Response Optimization

**Keep Response Size Small**
- Only return necessary fields
- Avoid nested objects
- Use gzip compression
- Target response size: < 1KB

**Performance Headers**:
```
Content-Type: application/json; charset=utf-8
Cache-Control: private, max-age=600
X-Response-Time: 45ms
```

### 3. Database Optimization (UserService)

**Required Indexes**:
```sql
-- Primary lookup index
CREATE INDEX idx_users_user_id ON users(user_id);

-- For faster contact lookups
CREATE INDEX idx_users_email ON users(email);
CREATE INDEX idx_users_active ON users(is_active);

-- Composite index for common queries
CREATE INDEX idx_users_contact_lookup ON users(user_id, is_active, email_verified);
```

**Query Optimization**:
```sql
-- Use SELECT only required fields (avoid SELECT *)
SELECT user_id, email, push_token, phone_number,
       prefers_email, prefers_push, prefers_sms,
       is_active, email_verified, push_token_last_updated
FROM users
WHERE user_id = $1 AND is_active = true
LIMIT 1;
```

### 4. Connection Pooling

**UserService Database**:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=...;Port=5432;Database=...;Min Pool Size=10;Max Pool Size=100;Connection Lifetime=300"
  }
}
```

**NotificationGateway HTTP Client**:
```csharp
// Already configured in your Program.cs
builder.Services.AddHttpClient("UserService", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("User-Agent", "NotificationGateway/1.0");
});
```

### 5. Circuit Breaker Pattern

**Already Implemented in Gateway** ✅
- Failure Threshold: 5 failures
- Break Duration: 30 seconds
- Sample Period: 60 seconds

**UserService Recommendation**:
- Implement health checks: `GET /health`
- Graceful degradation when database is slow
- Return cached data if DB query > 500ms

---

## Health Check Endpoint (Required)

### GET /health

**Purpose**: Allow NotificationGateway to monitor UserService availability

```json
{
  "status": "healthy",
  "timestamp": "2025-01-09T10:30:00Z",
  "services": {
    "database": "healthy",
    "cache": "healthy"
  },
  "responseTime": "25ms"
}
```

**States**:
- `healthy`: All systems operational
- `degraded`: Some non-critical issues
- `unhealthy`: Service cannot fulfill requests

---

## Rate Limiting

### UserService Should Implement:
- Per-IP: 1000 requests/minute
- Per-User: 100 requests/minute
- Per-Service (NotificationGateway): 10,000 requests/minute

**Rate Limit Headers**:
```
X-RateLimit-Limit: 10000
X-RateLimit-Remaining: 9850
X-RateLimit-Reset: 1704794400
```

---

## Monitoring & Logging

### Metrics to Track (UserService):
1. **Request Rate**: Requests per second
2. **Response Time**: P50, P95, P99 latency
3. **Error Rate**: 4xx and 5xx responses
4. **Database Query Time**: Time spent in DB queries
5. **Cache Hit Rate**: % of requests served from cache

### Logging Requirements:
```json
{
  "timestamp": "2025-01-09T10:30:00.123Z",
  "level": "info",
  "service": "user-service",
  "endpoint": "/v1/users/{user_id}/contact",
  "method": "GET",
  "userId": "user_123",
  "traceId": "550e8400-e29b-41d4-a716-446655440000",
  "responseTime": 45,
  "statusCode": 200,
  "cacheHit": false
}
```

---

## Testing & Validation

### Load Testing Requirements:
```bash
# UserService must pass these benchmarks
- 1,000 requests/minute sustained for 10 minutes
- P95 response time < 100ms
- 0% error rate under normal load
- Graceful degradation under 2x load
```

### Integration Test Scenarios:
1. ✅ **Success**: Valid user_id returns contact data
2. ✅ **User Not Found**: Invalid user_id returns 404
3. ✅ **Service Timeout**: Gateway handles slow responses
4. ✅ **Service Down**: Circuit breaker opens correctly
5. ✅ **Partial Data**: Handle missing optional fields
6. ✅ **Cache Invalidation**: Fresh data after user updates

---

## Configuration Examples

### NotificationGateway (appsettings.json)
```json
{
  "Services": {
    "UserService": {
      "BaseUrl": "https://user-service.example.com",
      "TimeoutSeconds": 10,
      "CacheDurationMinutes": 10,
      "RetryAttempts": 3
    }
  }
}
```

### UserService (appsettings.json)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "postgres://..."
  },
  "Cache": {
    "Provider": "Redis",
    "ConnectionString": "redis://...",
    "DefaultExpirationMinutes": 10
  },
  "RateLimit": {
    "PerService": 10000,
    "PerMinute": true
  }
}
```

---

## Migration Checklist

### Phase 1: Basic Integration
- [ ] Implement GET /v1/users/{user_id}/contact endpoint
- [ ] Return minimum required fields
- [ ] Add X-Trace-Id header support
- [ ] Implement proper error responses
- [ ] Add /health endpoint

### Phase 2: Performance
- [ ] Add database indexes
- [ ] Implement connection pooling
- [ ] Add response caching headers
- [ ] Optimize query performance
- [ ] Enable gzip compression

### Phase 3: Reliability
- [ ] Implement circuit breaker
- [ ] Add rate limiting
- [ ] Set up monitoring/alerting
- [ ] Implement graceful degradation
- [ ] Add cache invalidation strategy

### Phase 4: Production Ready
- [ ] Load testing (1000+ req/min)
- [ ] Security audit
- [ ] Enable JWT authentication
- [ ] Set up distributed tracing
- [ ] Documentation complete

---

## Quick Start Example (Node.js/Express)

```javascript
// UserService - Basic Implementation
app.get('/v1/users/:user_id/contact', async (req, res) => {
  const { user_id } = req.params;
  const traceId = req.headers['x-trace-id'];
  
  try {
    const user = await db.query(
      `SELECT user_id, email, push_token, 
              prefers_email, prefers_push 
       FROM users 
       WHERE user_id = $1 AND is_active = true`,
      [user_id]
    );
    
    if (!user) {
      return res.status(404).json({
        success: false,
        message: 'User not found',
        error: 'user_not_found',
        data: null
      });
    }
    
    res.set('Cache-Control', 'private, max-age=600');
    res.json({
      success: true,
      message: 'User contact retrieved successfully',
      data: {
        userId: user.user_id,
        email: user.email,
        pushToken: user.push_token,
        prefersEmail: user.prefers_email,
        prefersPush: user.prefers_push
      }
    });
  } catch (error) {
    console.error({ traceId, error, userId: user_id });
    res.status(500).json({
      success: false,
      message: 'Internal server error',
      error: 'internal_server_error',
      data: null
    });
  }
});
```

---

## Support & Questions

For integration support, contact the NotificationGateway team or refer to:
- System Design Diagram
- API Documentation (Swagger)
- Distributed Tracing Dashboard

---

**Last Updated**: 2025-01-09  
**Version**: 1.0  
**Status**: Ready for Implementation

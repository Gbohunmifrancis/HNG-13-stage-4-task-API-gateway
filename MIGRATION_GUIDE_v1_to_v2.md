# Migration Guide: v1 to v2

## Overview

This guide helps you migrate your services from NotificationGateway v1 to v2. The v2 update introduces structured types, better validation, and clearer semantics.

---

## Breaking Changes Summary

| Change | Impact | Action Required |
|--------|--------|-----------------|
| `channel` → `notification_type` | HIGH | Update all request payloads |
| `template_key` → `template_code` | HIGH | Rename field in requests |
| `idempotency_key` → `request_id` | HIGH | Rename field in requests |
| `variables` structure changed | HIGH | Update to UserData format |
| Status values changed | MEDIUM | Update status handling logic |
| Queue message format changed | HIGH | Update queue consumers |

---

## Step-by-Step Migration

### Step 1: Update Request Payloads

#### Before (v1)
```json
{
  "user_id": "user-123",
  "template_key": "welcome_email",
  "channel": "email",
  "variables": {
    "user_name": "John",
    "verify_link": "https://..."
  },
  "idempotency_key": "key-123"
}
```

#### After (v2)
```json
{
  "notification_type": "email",           // ✅ Was "channel"
  "user_id": "user-123",
  "template_code": "welcome_email",       // ✅ Was "template_key"
  "variables": {                          // ✅ Structured format
    "name": "John",                       // ✅ Must include "name"
    "link": "https://...",                // ✅ Must include "link"
    "meta": {                             // ✅ Optional additional data
      "original_user_name": "John"
    }
  },
  "request_id": "key-123",                // ✅ Was "idempotency_key"
  "priority": 0,                          // ✅ NEW: Optional
  "metadata": {}                          // ✅ NEW: Optional
}
```

### Step 2: Update Code

#### C# Example

**Before (v1):**
```csharp
var request = new
{
    user_id = userId,
    template_key = "welcome_email",
    channel = "email",
    variables = new Dictionary<string, string>
    {
        { "user_name", userName },
        { "verify_link", verifyLink }
    },
    idempotency_key = $"welcome-{userId}"
};
```

**After (v2):**
```csharp
var request = new
{
    notification_type = "email",                    // Changed
    user_id = userId,
    template_code = "welcome_email",                // Changed
    variables = new                                 // Changed to structured
    {
        name = userName,
        link = verifyLink,
        meta = new Dictionary<string, object>       // Optional extras
        {
            { "registration_source", "web" }
        }
    },
    request_id = $"welcome-{userId}",               // Changed
    priority = 1,                                   // New
    metadata = new                                  // New
    {
        source_service = "auth-service",
        event_type = "user_registration"
    }
};
```

#### Node.js/JavaScript Example

**Before (v1):**
```javascript
const request = {
  user_id: userId,
  template_key: 'welcome_email',
  channel: 'email',
  variables: {
    user_name: userName,
    verify_link: verifyLink
  },
  idempotency_key: `welcome-${userId}`
};
```

**After (v2):**
```javascript
const request = {
  notification_type: 'email',              // Changed
  user_id: userId,
  template_code: 'welcome_email',          // Changed
  variables: {                             // Changed structure
    name: userName,
    link: verifyLink,
    meta: {                                // Optional extras
      registration_source: 'web'
    }
  },
  request_id: `welcome-${userId}`,         // Changed
  priority: 1,                             // New
  metadata: {                              // New
    source_service: 'auth-service',
    event_type: 'user_registration'
  }
};
```

#### Python Example

**Before (v1):**
```python
request = {
    "user_id": user_id,
    "template_key": "welcome_email",
    "channel": "email",
    "variables": {
        "user_name": user_name,
        "verify_link": verify_link
    },
    "idempotency_key": f"welcome-{user_id}"
}
```

**After (v2):**
```python
request = {
    "notification_type": "email",          # Changed
    "user_id": user_id,
    "template_code": "welcome_email",      # Changed
    "variables": {                         # Changed structure
        "name": user_name,
        "link": verify_link,
        "meta": {                          # Optional extras
            "registration_source": "web"
        }
    },
    "request_id": f"welcome-{user_id}",    # Changed
    "priority": 1,                         # New
    "metadata": {                          # New
        "source_service": "auth-service",
        "event_type": "user_registration"
    }
}
```

---

### Step 3: Update Queue Consumers

#### Message Format Changes

**Before (v1):**
```json
{
  "traceId": "...",
  "notificationId": "...",
  "userId": "...",
  "templateKey": "welcome_email",          // ← Old name
  "variables": {                           // ← Dictionary of strings
    "user_name": "John",
    "verify_link": "https://..."
  },
  "notificationType": "email",
  "createdAt": "..."
}
```

**After (v2):**
```json
{
  "traceId": "...",
  "notificationId": "...",
  "userId": "...",
  "templateCode": "welcome_email",         // ← New name
  "variables": {                           // ← Structured object
    "name": "John",
    "link": "https://...",
    "meta": {}
  },
  "notificationType": "email",
  "priority": 1,                           // ← New field
  "metadata": {},                          // ← New field
  "createdAt": "..."
}
```

#### Update Consumer Code

**C# Consumer - Before (v1):**
```csharp
public async Task Consume(ConsumeContext<INotificationMessage> context)
{
    var message = context.Message;
    
    var userName = message.Variables["user_name"];
    var verifyLink = message.Variables["verify_link"];
    
    var emailBody = await RenderTemplate(
        message.TemplateKey,              // Old property
        message.Variables);
    
    await SendEmail(userName, emailBody);
}
```

**C# Consumer - After (v2):**
```csharp
public async Task Consume(ConsumeContext<INotificationMessage> context)
{
    var message = context.Message;
    
    var userName = message.Variables.Name;          // Structured access
    var verifyLink = message.Variables.Link;        // Structured access
    
    var emailBody = await RenderTemplate(
        message.TemplateCode,                       // New property
        message.Variables);
    
    // Use priority if needed
    var emailPriority = message.Priority >= 2 
        ? EmailPriority.High 
        : EmailPriority.Normal;
    
    await SendEmail(userName, emailBody, emailPriority);
}
```

**Node.js Consumer - Before (v1):**
```javascript
async function processMessage(message) {
  const userName = message.variables.user_name;
  const verifyLink = message.variables.verify_link;
  
  const emailBody = await renderTemplate(
    message.templateKey,
    message.variables
  );
  
  await sendEmail(userName, emailBody);
}
```

**Node.js Consumer - After (v2):**
```javascript
async function processMessage(message) {
  const userName = message.variables.name;        // Changed
  const verifyLink = message.variables.link;      // Changed
  
  const emailBody = await renderTemplate(
    message.templateCode,                         // Changed
    message.variables
  );
  
  // Use priority if needed
  const priority = message.priority >= 2 ? 'high' : 'normal';
  
  await sendEmail(userName, emailBody, priority);
}
```

---

### Step 4: Update Status Callbacks

#### Endpoint Change

**Before (v1):**
```
POST /api/v1/notifications/status
```

**After (v2):**
```
POST /api/v1/notifications/{email|push}/status
```

The notification type is now part of the URL path.

#### Request Payload Changes

**Before (v1):**
```json
{
  "notification_id": "uuid",
  "status": "sent"                // or "delivered", "failed"
}
```

**After (v2):**
```json
{
  "notification_id": "uuid",
  "status": "delivered",          // Only: "delivered", "pending", "failed"
  "timestamp": "2025-11-10T...",  // Optional
  "error": null                    // Optional, required if failed
}
```

#### Status Values Changed

| v1 Status | v2 Status | Notes |
|-----------|-----------|-------|
| `pending` | `pending` | ✅ No change |
| `queued` | ❌ Removed | Gateway handles this internally |
| `sent` | ❌ Removed | Use `delivered` instead |
| `delivered` | `delivered` | ✅ No change |
| `failed` | `failed` | ✅ No change |

#### Update Status Callback Code

**Before (v1):**
```csharp
await httpClient.PostAsJsonAsync(
    "/v1/notifications/status",
    new { 
        notification_id = notificationId, 
        status = "sent" 
    });
```

**After (v2):**
```csharp
await httpClient.PostAsJsonAsync(
    "/v1/notifications/email/status",        // ← Path includes type
    new { 
        notification_id = notificationId, 
        status = "delivered",                 // ← Changed from "sent"
        timestamp = DateTime.UtcNow,          // ← Added
        error = (string?)null                 // ← Added
    });
```

**Node.js:**
```javascript
// Before (v1)
await axios.post('/v1/notifications/status', {
  notification_id: notificationId,
  status: 'sent'
});

// After (v2)
await axios.post('/v1/notifications/email/status', {  // Path changed
  notification_id: notificationId,
  status: 'delivered',                                 // Value changed
  timestamp: new Date().toISOString(),                 // Added
  error: null                                          // Added
});
```

---

### Step 5: Update Template Variables

If you have email/push templates, update variable names:

#### Template Updates

**Before (v1):**
```html
<h1>Hello {{user_name}}!</h1>
<a href="{{verify_link}}">Verify Email</a>
<p>{{custom_field}}</p>
```

**After (v2):**
```html
<h1>Hello {{name}}!</h1>
<a href="{{link}}">Verify Email</a>
<p>{{meta.custom_field}}</p>
```

#### Standard Variables (Always Available)
- `{{name}}` - User's name
- `{{link}}` - Action URL

#### Custom Variables (In meta)
- `{{meta.your_key}}` - Any custom data

---

### Step 6: Update Tests

#### Integration Test Example

**Before (v1):**
```csharp
[Test]
public async Task SendNotification_ReturnsSuccess()
{
    var request = new
    {
        user_id = "test-user",
        template_key = "test_template",
        channel = "email",
        variables = new Dictionary<string, string>
        {
            { "user_name", "Test" },
            { "verify_link", "https://test.com" }
        },
        idempotency_key = "test-key"
    };
    
    var response = await _client.PostAsJsonAsync(
        "/v1/notifications", request);
    
    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
}
```

**After (v2):**
```csharp
[Test]
public async Task SendNotification_ReturnsSuccess()
{
    var request = new
    {
        notification_type = "email",               // Changed
        user_id = "test-user",
        template_code = "test_template",           // Changed
        variables = new                            // Changed structure
        {
            name = "Test",
            link = "https://test.com",
            meta = new Dictionary<string, object>()
        },
        request_id = "test-key",                   // Changed
        priority = 0,                              // Added
        metadata = new { }                         // Added
    };
    
    var response = await _client.PostAsJsonAsync(
        "/v1/notifications", request);
    
    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
    
    var content = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
    Assert.That(content.Data.notification_type, Is.EqualTo("email"));
}
```

---

## Migration Checklist

### For Services Sending Notifications

- [ ] Update request payload structure
- [ ] Change `channel` to `notification_type` (enum)
- [ ] Change `template_key` to `template_code`
- [ ] Change `idempotency_key` to `request_id`
- [ ] Update `variables` to structured format (name, link, meta)
- [ ] Add optional `priority` field
- [ ] Add optional `metadata` field
- [ ] Update error handling for new validation messages
- [ ] Update tests

### For Email/Push Services

- [ ] Update queue consumer to handle new message format
- [ ] Change `message.TemplateKey` to `message.TemplateCode`
- [ ] Update variable access (structured object, not dictionary)
- [ ] Handle `priority` field for prioritization
- [ ] Handle `metadata` field for tracking
- [ ] Update status callback endpoint (include type in path)
- [ ] Change status values ("sent" → "delivered")
- [ ] Add `timestamp` and `error` fields to status updates
- [ ] Update templates to use new variable names
- [ ] Update tests

### For User Service

- [ ] Verify `/v1/users/{userId}/contact` endpoint exists
- [ ] Return expected format with email and push_token
- [ ] Implement user preferences (prefers_email, prefers_push)
- [ ] (Optional) Add user creation endpoint

---

## Backward Compatibility

**⚠️ v2 is NOT backward compatible with v1.**

You must update all services before deploying v2. Consider:

1. **Blue-Green Deployment**
   - Deploy v2 to new environment
   - Update all services to use v2
   - Switch traffic to v2
   - Decommission v1

2. **Maintenance Window**
   - Schedule downtime
   - Deploy v2
   - Update all services
   - Verify functionality

3. **Gradual Migration**
   - Not recommended due to queue message format changes
   - If required, run v1 and v2 in parallel with separate queues

---

## Testing Your Migration

### 1. Local Testing
```bash
# Send test notification
curl -X POST http://localhost:5000/v1/notifications \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notification_type": "email",
    "user_id": "test-user",
    "template_code": "test",
    "variables": {
      "name": "Test User",
      "link": "https://test.com"
    },
    "request_id": "test-123"
  }'
```

### 2. Verify Queue Message
```bash
# Check RabbitMQ management UI
# http://localhost:15672
# Verify message structure in email.queue or push.queue
```

### 3. Test Idempotency
```bash
# Send same request twice
# Verify second request returns existing notification
```

### 4. Test Status Update
```bash
curl -X POST http://localhost:5000/v1/notifications/email/status \
  -H "Authorization: Bearer $SERVICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notification_id": "uuid-from-previous-step",
    "status": "delivered",
    "timestamp": "2025-11-10T20:00:00Z"
  }'
```

---

## Rollback Plan

If issues arise after migration:

1. **Stop v2 Gateway**
2. **Redeploy v1 Gateway**
3. **Revert service changes**
4. **Clear RabbitMQ queues** (if message format incompatible)
5. **Restore database** to pre-migration state (if needed)

Keep v1 deployment artifacts and database backup for quick rollback.

---

## Need Help?

- Review [MICROSERVICE_INTEGRATION_GUIDE.md](./MICROSERVICE_INTEGRATION_GUIDE.md)
- Check [QUICK_REFERENCE.md](./QUICK_REFERENCE.md)
- Contact NotificationGateway team
- Review Swagger UI: `/swagger`

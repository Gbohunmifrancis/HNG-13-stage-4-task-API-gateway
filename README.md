# Notification Gateway Service v2.0

## 🚀 Overview

The **Notification Gateway Service** is the entry point for the distributed notification system. It acts as an API Gateway using **Ocelot** to route requests to microservices and implements business logic to queue notification messages to RabbitMQ for asynchronous processing.

**Version 2.0** introduces structured types, better validation, priority handling, and improved service-to-service communication.

---

## 📚 Documentation

- **[Microservice Integration Guide](./MICROSERVICE_INTEGRATION_GUIDE.md)** - Complete guide for integrating other services
- **[Quick Reference](./QUICK_REFERENCE.md)** - Quick start and API reference
- **[Migration Guide (v1 → v2)](./MIGRATION_GUIDE_v1_to_v2.md)** - Step-by-step migration from v1
- **[Swagger UI](http://localhost:5000/swagger)** - Interactive API documentation

## 🔌 Connected Services

- **User Service**: https://hng-internship-task-production.up.railway.app
- **Template Service**: https://template-micro-service-production.up.railway.app
- **RabbitMQ**: CloudAMQP (chimpanzee.rmq.cloudamqp.com)

## 🛣️ Gateway Routes (Ocelot Proxy)

### User Service Routes
- `POST /gateway/auth/login` → User Service login
- `POST /gateway/auth/register` → User Service registration
- `POST /gateway/auth/refresh` → Refresh JWT token
- `GET /gateway/users/{user_id}` → Get user details
- `GET /gateway/users/{user_id}/contact` → Get user contact info
- `PUT /gateway/users/{user_id}/push_token` → Update push token

### Template Service Routes
- `GET /gateway/templates` → List all templates (with pagination & filtering)
- `POST /gateway/templates` → Create new template
- `GET /gateway/templates/{id}` → Get template by ID
- `PATCH /gateway/templates/{id}` → Update template
- `GET /gateway/templates/health` → Template service health check

---

## ✨ What's New in v2.0

### Breaking Changes
- ✅ **Structured Request Format**: `notification_type` (enum), `template_code`, `request_id`
- ✅ **UserData Model**: Variables now require `name`, `link`, and optional `meta`
- ✅ **Simplified Status**: Only `pending`, `delivered`, `failed` (removed `queued`, `sent`)
- ✅ **Type-Safe Endpoints**: Status updates now include notification type in URL path

### New Features
- ✅ **Priority Handling**: Prioritize notifications with integer priority levels
- ✅ **Metadata Support**: Track additional context with flexible metadata field
- ✅ **Better Idempotency**: Renamed `idempotency_key` to `request_id` for clarity
- ✅ **Enhanced Validation**: Stronger validation with clear error messages

---

## Architecture

This service implements a **hybrid pattern**:
- **Ocelot Gateway**: Proxies requests to User Service and Template Service
- **Custom API Controller**: Handles the main notification endpoint with queue routing logic

```
┌─────────────────────────────────────────┐
│     Notification Gateway Service        │
│  ┌───────────────────────────────────┐  │
│  │   NotificationsController         │  │
│  │   POST /v1/notifications          │  │
│  └───────────┬───────────────────────┘  │
│              │                           │
│  ┌───────────▼───────────────────────┐  │
│  │   Ocelot Gateway (Proxy)          │  │
│  │   /gateway/users/*                │  │
│  │   /gateway/templates/*            │  │
│  └───────────────────────────────────┘  │
└─────────────────────────────────────────┘
           │                │
           ▼                ▼
    ┌──────────┐     ┌──────────────┐
    │   User   │     │   Template   │
    │ Service  │     │   Service    │
    └──────────┘     └──────────────┘
           │
           ▼
    ┌──────────────────────────────┐
    │       RabbitMQ Exchange       │
    │   notifications.direct        │
    └──────────┬──────────┬─────────┘
               │          │
      ┌────────▼──┐   ┌───▼────────┐
      │email.queue│   │ push.queue │
      └───────────┘   └────────────┘
```

## Features

### 1. ✅ Entry Point for Notifications
- Validates and authenticates requests
- Generates unique trace IDs for correlation
- Returns 202 Accepted for async processing

### 2. ✅ Queue Routing
- Routes to `email.queue` or `push.queue` based on user preferences
- Supports multiple notification channels per request
- Implements idempotency via trace IDs

### 3. ✅ Service Discovery & Proxy
- Proxies requests to User Service and Template Service
- Configurable service endpoints via `ocelot.json`

### 4. ✅ Circuit Breaker Pattern
- Prevents cascading failures
- Automatically trips after 15 failures
- Resets after 5 minutes

### 5. ✅ Retry System
- Exponential backoff (1s → 30s)
- Up to 5 retries per message
- Failed messages route to dead-letter queue

### 6. ✅ Health Checks
- `/health` endpoint for monitoring
- Checks RabbitMQ connection status

### 7. ✅ snake_case Naming Convention
- All JSON request/response fields follow snake_case
- Configured globally via `JsonNamingPolicy`

## Tech Stack

- **.NET 8.0** - Framework
- **Ocelot 24.0.1** - API Gateway
- **MassTransit 8.5.5** - Message Bus abstraction
- **RabbitMQ** - Message Queue
- **Swagger/OpenAPI** - API Documentation

## Prerequisites

- .NET 8.0 SDK or later
- RabbitMQ server running on `localhost:5672`
- User Service running on `http://localhost:5001`
- Template Service running on `http://localhost:5002` (optional)

## Installation

### 1. Install RabbitMQ

**Windows (using Chocolatey):**
```powershell
choco install rabbitmq
```

**Docker:**
```bash
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

### 2. Restore Dependencies
```powershell
dotnet restore
```

### 3. Configure Services

Update `appsettings.json` or `appsettings.Development.json`:

```json
{
  "RabbitMQ": {
    "Host": "localhost",
    "Username": "guest",
    "Password": "guest"
  },
  "Services": {
    "UserService": {
      "BaseUrl": "http://localhost:5001"
    },
    "TemplateService": {
      "BaseUrl": "http://localhost:5002"
    }
  }
}
```

## Running the Service

### Development
```powershell
dotnet run
```

The service will start on:
- **HTTP**: `http://localhost:5000`
- **HTTPS**: `https://localhost:5001`

### Production
```powershell
dotnet publish -c Release
cd bin/Release/net8.0/publish
dotnet NotificationGateway.dll
```

## API Endpoints

### 1. Create Notification
**POST** `/v1/notifications`

Creates a new notification request and queues it for processing.

**Request Body:**
```json
{
  "user_id": "user-123",
  "template_key": "welcome_email",
  "variables": {
    "name": "John Doe",
    "signup_date": "2025-11-09"
  }
}
```

**Response (202 Accepted):**
```json
{
  "success": true,
  "message": "Notification request queued successfully.",
  "data": {
    "trace_id": "0HMVQ9J8F3G4T:00000001"
  },
  "error": null,
  "meta": null
}
```

**Error Responses:**

400 Bad Request - Invalid input
```json
{
  "success": false,
  "message": "Invalid request: user_id and template_key are required.",
  "error": "validation_error"
}
```

400 Bad Request - User not found
```json
{
  "success": false,
  "message": "User not found or user service unavailable.",
  "error": "user_service_error"
}
```

### 2. Health Check
**GET** `/health`

Returns the health status of the service and its dependencies.

**Response:**
```json
{
  "status": "Healthy",
  "results": {
    "self": {
      "status": "Healthy"
    },
    "rabbitmq": {
      "status": "Healthy"
    }
  }
}
```

### 3. Proxy Endpoints (Ocelot)

#### Get User Contact Info
**GET** `/gateway/users/{user_id}/contact`

Proxies to: `http://localhost:5001/v1/users/{user_id}/contact`

#### Get Template
**GET** `/gateway/templates/{template_key}`

Proxies to: `http://localhost:5002/v1/templates/{template_key}`

#### List Templates
**GET** `/gateway/templates`

Proxies to: `http://localhost:5002/v1/templates`

## Configuration Files

### ocelot.json
Defines routing rules for the API Gateway. Each route specifies:
- `UpstreamPathTemplate`: Client-facing path
- `DownstreamPathTemplate`: Internal service path
- `DownstreamHostAndPorts`: Target service address

Example:
```json
{
  "DownstreamScheme": "http",
  "DownstreamHostAndPorts": [
    { "Host": "localhost", "Port": 5001 }
  ],
  "DownstreamPathTemplate": "/v1/users/{user_id}/contact",
  "UpstreamPathTemplate": "/gateway/users/{user_id}/contact",
  "UpstreamHttpMethod": [ "Get" ]
}
```

### appsettings.json
Main configuration including:
- RabbitMQ connection settings
- Service URLs (User Service, Template Service)
- Queue names
- Logging levels

## Message Queue Structure

### Exchange: `notifications.direct`
- Type: Direct
- Durable: Yes

### Queues:
- **email.queue**: Consumed by Email Service
- **push.queue**: Consumed by Push Service
- **failed.queue**: Dead Letter Queue for permanent failures

### Message Format:
```json
{
  "trace_id": "0HMVQ9J8F3G4T:00000001",
  "user_id": "user-123",
  "template_key": "welcome_email",
  "variables": {
    "name": "John Doe"
  },
  "notification_type": "email",
  "created_at": "2025-11-09T10:30:00Z"
}
```

## Key Technical Implementations

### 1. Circuit Breaker
Configured in `Program.cs` via MassTransit:
```csharp
cfg.UseCircuitBreaker(cb =>
{
    cb.TrackingPeriod = TimeSpan.FromMinutes(1);
    cb.TripThreshold = 15;        // Trip after 15 failures
    cb.ActiveThreshold = 10;      // Consider active after 10 calls
    cb.ResetInterval = TimeSpan.FromMinutes(5);
});
```

### 2. Retry System
Exponential backoff with 5 attempts:
```csharp
cfg.UseMessageRetry(r => r.Exponential(
    retryLimit: 5,
    minInterval: TimeSpan.FromSeconds(1),
    maxInterval: TimeSpan.FromSeconds(30),
    intervalDelta: TimeSpan.FromSeconds(2)
));
```

### 3. Idempotency
Uses `HttpContext.TraceIdentifier` as correlation ID to track and deduplicate requests.

### 4. Service Communication
- **Synchronous (REST)**: User preference lookups via HttpClient
- **Asynchronous (Queue)**: Notification processing via RabbitMQ

## Monitoring & Debugging

### View Logs
```powershell
# In the terminal where the service is running
```

Logs include:
- Trace IDs for request correlation
- Queue routing decisions
- Service call results
- Error details

### RabbitMQ Management UI
Access at: `http://localhost:15672`
- Username: `guest`
- Password: `guest`

View:
- Message rates
- Queue lengths
- Connection status
- Consumer activity

## Performance Targets

- ✅ API Gateway response < 100ms
- ✅ Handles 1,000+ notifications/minute
- ✅ 99.5% delivery success rate (with retries)
- ✅ Horizontal scaling support

## Deployment

### Docker
Create `Dockerfile`:
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["NotificationGateway.csproj", "./"]
RUN dotnet restore
COPY . .
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "NotificationGateway.dll"]
```

Build and run:
```bash
docker build -t notification-gateway .
docker run -p 5000:80 notification-gateway
```

### Environment Variables
Override settings via environment variables:
```bash
RabbitMQ__Host=rabbitmq-server
RabbitMQ__Username=admin
RabbitMQ__Password=secret
Services__UserService__BaseUrl=http://user-service:5001
```

## Testing

### Manual Testing with curl
```powershell
# Create notification
curl -X POST http://localhost:5000/v1/notifications `
  -H "Content-Type: application/json" `
  -d '{
    "user_id": "user-123",
    "template_key": "welcome_email",
    "variables": {
      "name": "John Doe"
    }
  }'

# Check health
curl http://localhost:5000/health
```

### Swagger UI
Navigate to: `http://localhost:5000/swagger`

Test all endpoints interactively.

## Troubleshooting

### RabbitMQ Connection Failed
```
Error: Unable to connect to RabbitMQ
```
**Solution**: Ensure RabbitMQ is running on `localhost:5672`

### User Service Unavailable
```
Error: user_service_error
```
**Solution**: 
1. Check User Service is running on configured port
2. Verify `appsettings.json` has correct URL
3. Check network connectivity

### Port Already in Use
```
Error: Address already in use
```
**Solution**: Change port in `launchSettings.json` or stop conflicting process

## Project Structure

```
NotificationGateway/
├── Controllers/
│   └── NotificationsController.cs   # Main notification endpoint
├── Models/
│   ├── ApiResponse.cs                # Standard response wrapper
│   ├── NotificationRequest.cs        # Request DTO
│   └── UserContactDto.cs             # User service response
├── Contracts/
│   ├── INotificationMessage.cs       # Message interface
│   └── NotificationMessage.cs        # Message implementation
├── Program.cs                         # Service configuration
├── ocelot.json                        # Gateway routing rules
├── appsettings.json                   # Configuration
└── NotificationGateway.csproj        # Project file
```

## Next Steps

1. **Implement Authentication**: Add JWT Bearer authentication
2. **Add Rate Limiting**: Prevent abuse with rate limits
3. **Implement Caching**: Cache user preferences with Redis
4. **Add Metrics**: Integrate Prometheus for monitoring
5. **CI/CD Pipeline**: Automate deployment with GitHub Actions

## Contributing

This service is part of the HNG Stage 4 backend task. For questions or issues, contact your team members.

## License

MIT

---

**Built with ❤️ for HNG Stage 4 Backend Task**

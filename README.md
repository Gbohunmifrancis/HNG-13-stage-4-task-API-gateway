# Notification Gateway Service v2.0

## 🚀 Overview

The **Notification Gateway Service** is a high-performance, distributed API Gateway built with **.NET 8.0** that serves as the central entry point for a microservices-based notification system. It implements the **API Gateway pattern** using **Ocelot** for service proxying, combines custom business logic for notification processing, and leverages **RabbitMQ** for asynchronous message queueing.

**Version 2.0** introduces Redis caching, structured notification types, enhanced idempotency handling, priority-based routing, comprehensive validation, and production-ready reliability features including circuit breakers and exponential backoff retry mechanisms.

### Key Capabilities
- 🎯 **API Gateway**: Unified entry point for multiple microservices
- 📬 **Multi-Channel Notifications**: Email, Push, SMS support via message queuing
- 🔄 **Async Processing**: Non-blocking notification delivery via RabbitMQ
- 💾 **Redis Caching**: Distributed caching for user preferences and idempotency
- ⚡ **High Performance**: Handles 1,000+ notifications/minute with sub-100ms gateway response times
- 🔒 **Production Ready**: Circuit breakers, retry logic, health checks, and rate limiting
- 📊 **Enterprise Grade**: PostgreSQL persistence, comprehensive logging, and monitoring hooks

---

## � Table of Contents

- [Architecture](#architecture)
- [Features](#features)
- [Tech Stack](#tech-stack)
- [Prerequisites](#prerequisites)
- [Installation](#installation)
- [Configuration](#configuration)
- [Running the Service](#running-the-service)
- [API Documentation](#api-documentation)
- [Message Queue Structure](#message-queue-structure)
- [Redis Caching Strategy](#redis-caching-strategy)
- [Service Integration](#service-integration)
- [Deployment](#deployment)
- [Monitoring & Observability](#monitoring--observability)
- [Troubleshooting](#troubleshooting)
- [Contributing](#contributing)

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

The service implements a **hybrid microservices gateway pattern** combining:
- **Ocelot API Gateway**: Transparent HTTP proxying to downstream services
- **Custom Business Logic**: Intelligent notification routing and queue management
- **Distributed Caching**: Redis for high-speed data access
- **Event-Driven Processing**: RabbitMQ for reliable async message delivery
- **Database Persistence**: PostgreSQL for notification tracking and idempotency

### System Architecture Diagram

```
┌─────────────────────────────────────────────────────────────────────┐
│                    NOTIFICATION GATEWAY SERVICE                      │
│                         (Port 5000/5132)                             │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                 Ocelot API Gateway Layer                      │  │
│  │  • Routes: /gateway/users/*  → User Service                  │  │
│  │  • Routes: /gateway/templates/* → Template Service           │  │
│  │  • Authentication & Rate Limiting                            │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                    Redis Caching Layer                        │  │
│  │  • User preferences cache (5 min TTL)                        │  │
│  │  • Idempotency keys (1 hour TTL)                             │  │
│  │  • Distributed rate limiting                                 │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │           NotificationsController (Custom Logic)              │  │
│  │  • POST /v1/notifications                                     │  │
│  │  • Validates requests                                         │  │
│  │  • Generates request IDs (idempotency)                       │  │
│  │  • Checks cache → Calls User Service                         │  │
│  │  • Routes to appropriate queues                              │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                    MassTransit Layer                          │  │
│  │  • Circuit Breaker (trips after 15 failures)                 │  │
│  │  • Retry Logic (exponential backoff, 5 attempts)             │  │
│  │  • Message Publishing to RabbitMQ                            │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │              PostgreSQL Database Layer                        │  │
│  │  • Notification records & status tracking                    │  │
│  │  • Idempotency enforcement                                   │  │
│  └───────────────────────────────────────────────────────────────┘  │
└─────────────────┬─────────────────────────┬─────────────────────────┘
                  │                         │
                  │ REST                    │ AMQP
                  │                         │
      ┌───────────▼──────────┐    ┌────────▼──────────────────────────┐
      │   USER SERVICE       │    │      RABBITMQ BROKER              │
      │                      │    │  Exchange: notifications.direct   │
      │ • User profiles      │    │  Type: Direct                     │
      │ • Contact info       │    └────────┬──────────────┬───────────┘
      │ • Preferences        │             │              │
      └──────────────────────┘             │              │
                                           │              │
      ┌────────────────────────────────────┼──────────────┤
      │                                    │              │
┌─────▼──────────┐              ┌─────────▼───┐   ┌──────▼──────────┐
│ email.queue    │              │ push.queue  │   │  failed.queue   │
│                │              │             │   │  (Dead Letter)  │
│ • Welcome      │              │ • Mobile    │   │                 │
│ • Verification │              │ • Web Push  │   │ • Permanent     │
│ • Notifications│              │ • Alerts    │   │   Failures      │
└────────┬───────┘              └──────┬──────┘   └─────────────────┘
         │                             │
         │ Consumes                    │ Consumes
         │                             │
┌────────▼──────────┐          ┌───────▼─────────────┐
│  EMAIL SERVICE    │          │   PUSH SERVICE      │
│                   │          │                     │
│ • Template fill   │          │ • FCM/OneSignal     │
│ • SMTP/SendGrid   │          │ • Web Push          │
│ • Delivery status │          │ • Token validation  │
└───────────────────┘          └─────────────────────┘
         │                             │
         │                             │
         └──────────┬──────────────────┘
                    │
         ┌──────────▼──────────┐
         │  TEMPLATE SERVICE   │
         │                     │
         │ • Template storage  │
         │ • Version control   │
         │ • Multi-language    │
         └─────────────────────┘
```

### Request Flow

**POST /v1/notifications** processing pipeline:

1. **Request Validation** → Validate required fields (user_id, template_code, notification_type)
2. **Idempotency Check** → Check Redis cache → Check PostgreSQL database
3. **User Preference Lookup** → Check Redis cache → Call User Service (with circuit breaker)
4. **Cache User Data** → Store preferences in Redis (5 min TTL)
5. **Route Decision** → Determine email/push queues based on preferences
6. **Message Publishing** → Publish to RabbitMQ with retry logic (5 attempts, exponential backoff)
7. **Database Persistence** → Save notification record to PostgreSQL
8. **Response** → Return 202 Accepted with notification ID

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

### Core Framework
- **.NET 8.0** - Modern, cross-platform application framework
- **ASP.NET Core** - High-performance web framework

### API Gateway & Routing
- **Ocelot 24.0.1** - API Gateway for service proxying and route management

### Message Queue & Event Processing
- **MassTransit 8.5.5** - Message bus abstraction layer for RabbitMQ
- **RabbitMQ** - Reliable message broker for async processing

### Caching & Performance
- **Redis (StackExchange.Redis 2.8.16)** - Distributed in-memory caching
- **Microsoft.Extensions.Caching.StackExchangeRedis** - .NET Redis integration

### Database & Persistence
- **PostgreSQL** - Primary database for notification records
- **Entity Framework Core 9.0** - ORM and migrations
- **Npgsql 9.0.4** - PostgreSQL data provider for .NET

### Security & Authentication
- **JWT Bearer Authentication** - Token-based authentication
- **AspNetCoreRateLimit 5.0.0** - Rate limiting middleware

### Resilience & Reliability
- **Polly 8.6.4** - Resilience and transient-fault-handling library
- **Circuit Breaker Pattern** - Prevents cascade failures
- **Retry Policies** - Exponential backoff with configurable limits

### Monitoring & Health
- **HealthChecks.NpgSql** - PostgreSQL health checks
- **HealthChecks.RabbitMQ** - RabbitMQ connection monitoring
- **HealthChecks.Redis** - Redis connection monitoring

### API Documentation
- **Swashbuckle (Swagger/OpenAPI)** - Interactive API documentation

## Prerequisites

### Required
- **.NET 8.0 SDK** or later ([Download](https://dotnet.microsoft.com/download))
- **PostgreSQL 12+** - Database server
- **RabbitMQ 3.x** - Message broker ([Installation Guide](#installation))
- **Redis 6.x+** - Caching server (optional but recommended)

### Optional
- **Docker & Docker Compose** - For containerized deployment
- **Git** - For version control
- **Postman or curl** - For API testing

### External Services (Required for Full Functionality)
- **User Service** - User management and preferences API
- **Template Service** - Notification template management (optional)
- **Email Service** - Consumes from `email.queue`
- **Push Service** - Consumes from `push.queue`

## Installation

### 1. Clone the Repository

```bash
git clone <repository-url>
cd NotificationGateway
```

### 2. Install Dependencies

#### A. RabbitMQ

**Windows (using Chocolatey):**
```powershell
choco install rabbitmq
```

**macOS (using Homebrew):**
```bash
brew install rabbitmq
brew services start rabbitmq
```

**Linux (Ubuntu/Debian):**
```bash
sudo apt-get install rabbitmq-server
sudo systemctl start rabbitmq-server
sudo systemctl enable rabbitmq-server
```

**Docker:**
```bash
docker run -d --name rabbitmq \
  -p 5672:5672 \
  -p 15672:15672 \
  rabbitmq:3-management
```

#### B. Redis

**Windows:**
- Download from [Redis Windows](https://github.com/microsoftarchive/redis/releases)
- Or use Docker (recommended)

**macOS:**
```bash
brew install redis
brew services start redis
```

**Linux:**
```bash
sudo apt-get install redis-server
sudo systemctl start redis
sudo systemctl enable redis
```

**Docker:**
```bash
docker run -d --name redis \
  -p 6379:6379 \
  redis:latest
```

#### C. PostgreSQL

**Docker:**
```bash
docker run -d --name postgres \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -e POSTGRES_DB=notificationdb \
  -p 5432:5432 \
  postgres:15
```

### 3. Restore .NET Dependencies
```powershell
dotnet restore
```

### 4. Configure Application Settings

Create `appsettings.json` from the example template:

```bash
cp appsettings.json.example appsettings.json
```

Edit `appsettings.json` with your configuration:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=notificationdb;Username=postgres;Password=your_password"
  },
  
  "RabbitMQ": {
    "Enabled": true,
    "Host": "localhost",
    "Port": 5672,
    "VirtualHost": "/",
    "Username": "guest",
    "Password": "guest",
    "ConnectionString": "amqp://guest:guest@localhost:5672/"
  },

  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379",
    "InstanceName": "NotificationGateway:"
  },

  "ServiceUrls": {
    "UserService": "http://localhost:5001",
    "TemplateService": "http://localhost:5002"
  },

  "Jwt": {
    "SecretKey": "your-secure-jwt-secret-key-minimum-32-characters",
    "Issuer": "http://localhost:5000",
    "Audience": "http://localhost:5000"
  }
}
```

**⚠️ Security Note**: Never commit `appsettings.json` with real credentials to version control!

### 5. Run Database Migrations

```powershell
dotnet ef database update
```

This creates the necessary database schema including:
- `NotificationRecords` table
- Indexes for performance
- Constraints for data integrity

### 6. Verify Installation

Check that all services are running:

```bash
# Check RabbitMQ
curl http://localhost:15672  # Management UI (user: guest, pass: guest)

# Check Redis
redis-cli ping  # Should return PONG

# Check PostgreSQL
psql -h localhost -U postgres -d notificationdb -c "SELECT 1"
```

## Configuration

### Configuration File Structure

The application uses a hierarchical configuration system with the following priority (highest to lowest):
1. Environment variables
2. `appsettings.{Environment}.json`
3. `appsettings.json`

### Key Configuration Sections

#### ConnectionStrings
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=notificationdb;Username=postgres;Password=password"
  }
}
```

#### RabbitMQ Configuration
```json
{
  "RabbitMQ": {
    "Enabled": true,
    "Host": "localhost",
    "Port": 5672,
    "VirtualHost": "/",
    "Username": "guest",
    "Password": "guest",
    "ConnectionString": "amqp://guest:guest@localhost:5672/"
  }
}
```

#### Redis Configuration
```json
{
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379",
    "InstanceName": "NotificationGateway:",
    "AbortOnConnectFail": false,
    "ConnectTimeout": 5000,
    "SyncTimeout": 5000,
    "CacheTTL": {
      "UserPreferences": 300,
      "IdempotencyKey": 3600,
      "DefaultTTL": 600
    }
  }
}
```

#### Service URLs
```json
{
  "ServiceUrls": {
    "UserService": "http://localhost:5001",
    "TemplateService": "http://localhost:5002"
  }
}
```

#### JWT Authentication
```json
{
  "Jwt": {
    "SecretKey": "your-secret-key",
    "Issuer": "http://localhost:5000",
    "Audience": "http://localhost:5000"
  }
}
```

#### Rate Limiting
```json
{
  "IpRateLimiting": {
    "EnableEndpointRateLimiting": true,
    "StackBlockedRequests": false,
    "HttpStatusCode": 429,
    "GeneralRules": [
      {
        "Endpoint": "*",
        "Period": "1m",
        "Limit": 1000
      },
      {
        "Endpoint": "*/v1/notifications",
        "Period": "1m",
        "Limit": 100
      }
    ]
  }
}
```

### Environment Variables Override

You can override any configuration using environment variables:

```bash
# Database
export ConnectionStrings__DefaultConnection="Host=prod-db;..."

# RabbitMQ
export RabbitMQ__Host="prod-rabbitmq.example.com"
export RabbitMQ__Username="prod-user"
export RabbitMQ__Password="prod-password"

# Redis
export Redis__ConnectionString="prod-redis:6379"
export Redis__Enabled="true"

# Services
export ServiceUrls__UserService="https://user-service.production.com"
```

## Running the Service

### Development Mode

```powershell
# Run with hot reload
dotnet watch run

# Or standard run
dotnet run
```

The service will start on:
- **HTTP**: `http://localhost:5000`
- **HTTPS**: `https://localhost:5001`

Access points:
- **API**: `http://localhost:5000/v1/notifications`
- **Health Check**: `http://localhost:5000/health`
- **Swagger UI**: `http://localhost:5000/swagger`

### Production Mode

```powershell
# Build for production
dotnet publish -c Release -o ./publish

# Run the published app
cd publish
dotnet NotificationGateway.dll
```

### Using Docker

#### Single Container
```bash
docker build -t notification-gateway .
docker run -d \
  -p 5000:80 \
  -e RabbitMQ__Host=rabbitmq \
  -e Redis__ConnectionString=redis:6379 \
  --name gateway \
  notification-gateway
```

#### Docker Compose (Recommended)
```bash
docker-compose up -d
```

This starts:
- Notification Gateway
- RabbitMQ
- Redis
- PostgreSQL (if configured)

Access the service at `http://localhost:5000`

## API Documentation

### Base URL
```
Development: http://localhost:5000
Production: https://your-domain.com
```

### Authentication
Most endpoints require JWT Bearer token authentication:
```
Authorization: Bearer <your-jwt-token>
```

### Content Type
All requests and responses use JSON:
```
Content-Type: application/json
```

### Naming Convention
All JSON fields use **snake_case** naming convention.

---

### Endpoints

#### 1. Create Notification
**`POST /v1/notifications`**

Creates and queues a notification for asynchronous processing.

**Request Headers:**
```
Content-Type: application/json
Authorization: Bearer <token> (optional, based on configuration)
```

**Request Body:**
```json
{
  "user_id": "user-uuid-123",
  "notification_type": "email",
  "template_code": "welcome_email",
  "request_id": "unique-request-id-123",
  "priority": 1,
  "variables": {
    "user_name": "John Doe",
    "signup_date": "2025-11-09",
    "activation_link": "https://app.com/activate/token123"
  },
  "metadata": {
    "campaign_id": "onboarding-2025",
    "source": "web_signup"
  }
}
```

**Request Parameters:**
| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `user_id` | string | Yes | Unique user identifier |
| `notification_type` | enum | Yes | Type: `email`, `push`, or `sms` |
| `template_code` | string | Yes | Template identifier key |
| `request_id` | string | Yes | Idempotency key (prevents duplicates) |
| `priority` | integer | No | Priority level (1=high, 5=low), default: 3 |
| `variables` | object | No | Dynamic values for template |
| `metadata` | object | No | Additional context for tracking |

**Response (202 Accepted):**
```json
{
  "success": true,
  "message": "Notification queued successfully",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "request_id": "unique-request-id-123",
    "status": "pending",
    "queues": ["email.queue"],
    "created_at": "2025-11-12T10:30:00Z"
  },
  "error": null,
  "meta": {
    "trace_id": "0HMVQ9J8F3G4T:00000001"
  }
}
```

**Error Responses:**

*400 Bad Request - Validation Error*
```json
{
  "success": false,
  "message": "Validation failed",
  "data": null,
  "error": {
    "code": "VALIDATION_ERROR",
    "details": {
      "user_id": ["The user_id field is required"],
      "notification_type": ["Invalid notification type. Allowed: email, push, sms"]
    }
  },
  "meta": null
}
```

*409 Conflict - Duplicate Request*
```json
{
  "success": false,
  "message": "Duplicate request detected",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "original_request_id": "unique-request-id-123"
  },
  "error": {
    "code": "DUPLICATE_REQUEST"
  },
  "meta": null
}
```

*404 Not Found - User Not Found*
```json
{
  "success": false,
  "message": "User not found",
  "data": null,
  "error": {
    "code": "USER_NOT_FOUND",
    "details": "No user found with ID: user-uuid-123"
  },
  "meta": null
}
```

*503 Service Unavailable - Service Down*
```json
{
  "success": false,
  "message": "Service temporarily unavailable",
  "data": null,
  "error": {
    "code": "SERVICE_UNAVAILABLE",
    "details": "Circuit breaker is open. Retry after 5 minutes."
  },
  "meta": null
}
```

---

#### 2. Get Notification Status
**`GET /v1/notifications/{notification_id}`**

Retrieves the current status of a notification.

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Notification found",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "user_id": "user-uuid-123",
    "notification_type": "email",
    "status": "delivered",
    "created_at": "2025-11-12T10:30:00Z",
    "updated_at": "2025-11-12T10:30:15Z"
  },
  "error": null,
  "meta": null
}
```

---

#### 3. Update Notification Status (Internal)
**`PATCH /v1/notifications/{notification_type}/{notification_id}/status`**

Updates notification status. Used by Email/Push services.

**Request Body:**
```json
{
  "status": "delivered",
  "metadata": {
    "delivered_at": "2025-11-12T10:30:15Z",
    "provider": "sendgrid"
  }
}
```

**Response (200 OK):**
```json
{
  "success": true,
  "message": "Status updated successfully",
  "data": {
    "notification_id": "550e8400-e29b-41d4-a716-446655440000",
    "status": "delivered"
  },
  "error": null,
  "meta": null
}
```

---

#### 4. Health Check
**`GET /health`**

Returns the health status of the service and its dependencies.

**Response (200 OK - Healthy):**
```json
{
  "status": "Healthy",
  "totalDuration": "00:00:00.0523",
  "entries": {
    "self": {
      "status": "Healthy",
      "description": "Service is running",
      "duration": "00:00:00.0001"
    },
    "database": {
      "status": "Healthy",
      "description": "PostgreSQL connection successful",
      "duration": "00:00:00.0234"
    },
    "rabbitmq": {
      "status": "Healthy",
      "description": "RabbitMQ connection active",
      "duration": "00:00:00.0156"
    },
    "redis": {
      "status": "Healthy",
      "description": "Redis connection active",
      "duration": "00:00:00.0132"
    }
  }
}
```

**Response (503 Service Unavailable - Unhealthy):**
```json
{
  "status": "Unhealthy",
  "totalDuration": "00:00:05.0234",
  "entries": {
    "rabbitmq": {
      "status": "Unhealthy",
      "description": "Failed to connect to RabbitMQ",
      "exception": "Connection refused",
      "duration": "00:00:05.0100"
    }
  }
}
```

---

### Gateway Proxy Endpoints (Ocelot)

These endpoints transparently proxy to downstream services:

#### User Service Routes
- **`POST /gateway/auth/login`** → User Service authentication
- **`POST /gateway/auth/register`** → User registration
- **`GET /gateway/users/{user_id}`** → Get user profile
- **`GET /gateway/users/{user_id}/contact`** → Get user contact info
- **`PUT /gateway/users/{user_id}/push_token`** → Update push notification token

#### Template Service Routes
- **`GET /gateway/templates`** → List all templates (paginated)
- **`POST /gateway/templates`** → Create new template
- **`GET /gateway/templates/{id}`** → Get template by ID
- **`PATCH /gateway/templates/{id}`** → Update template
- **`DELETE /gateway/templates/{id}`** → Delete template

---

### Rate Limiting

The API implements rate limiting to prevent abuse:

| Endpoint | Limit | Window |
|----------|-------|--------|
| All endpoints | 1,000 requests | 1 minute |
| `/v1/notifications` | 100 requests | 1 minute |

**Rate Limit Response (429 Too Many Requests):**
```json
{
  "success": false,
  "message": "Rate limit exceeded",
  "data": null,
  "error": {
    "code": "RATE_LIMIT_EXCEEDED",
    "details": "Maximum 100 requests per minute exceeded. Retry after 45 seconds."
  },
  "meta": {
    "retry_after": 45
  }
}
```

## Redis Caching Strategy

The service implements a multi-layer caching strategy using Redis for optimal performance:

### Cache Keys & TTL

| Cache Key Pattern | TTL | Purpose |
|-------------------|-----|---------|
| `NotificationGateway:user:preferences:{user_id}` | 5 minutes | User notification preferences |
| `NotificationGateway:idempotency:{request_id}` | 1 hour | Duplicate request detection |
| `NotificationGateway:ratelimit:{ip}:{endpoint}` | 1 minute | Rate limiting counters |

### Caching Flow

**User Preferences Lookup:**
```
1. Check Redis cache → If HIT, return cached data
2. If MISS → Call User Service API
3. Store result in Redis with 5-minute TTL
4. Return data to caller
```

**Idempotency Checking:**
```
1. Check Redis for request_id → If EXISTS, return 409 Conflict
2. If NOT EXISTS → Check PostgreSQL database
3. If found in DB → Cache in Redis and return existing notification
4. If not found → Process new request and cache
```

### Cache Invalidation

- **User Preferences**: Auto-expire after 5 minutes (TTL)
- **Manual Invalidation**: When user updates preferences via User Service
- **Idempotency Keys**: Auto-expire after 1 hour

### Redis Configuration Options

```json
{
  "Redis": {
    "Enabled": true,
    "ConnectionString": "localhost:6379,password=secret,ssl=true",
    "InstanceName": "NotificationGateway:",
    "AbortOnConnectFail": false,
    "ConnectTimeout": 5000,
    "SyncTimeout": 5000,
    "DefaultDatabase": 0,
    "CacheTTL": {
      "UserPreferences": 300,
      "IdempotencyKey": 3600,
      "DefaultTTL": 600
    }
  }
}
```

### Fallback Behavior

If Redis is unavailable:
- Service continues to operate using direct database queries
- Performance degrades but functionality remains intact
- Health check reports Redis as unhealthy
- Circuit breaker may trip if failures exceed threshold

---

## Service Integration

### Integrating with the Notification Gateway

#### As a Service Consumer (Sending Notifications)

**1. Obtain Service Credentials**
```json
{
  "client_id": "your-service-client-id",
  "client_secret": "your-secure-secret",
  "gateway_url": "https://notification-gateway.example.com"
}
```

**2. Authenticate (if required)**
```bash
curl -X POST https://gateway.example.com/gateway/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "username": "service-account",
    "password": "service-password"
  }'
```

**3. Send Notification Request**
```bash
curl -X POST https://gateway.example.com/v1/notifications \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer YOUR_JWT_TOKEN" \
  -d '{
    "user_id": "user-123",
    "notification_type": "email",
    "template_code": "welcome_email",
    "request_id": "unique-id-12345",
    "variables": {
      "user_name": "John Doe"
    }
  }'
```

#### As a Queue Consumer (Email/Push Service)

**1. Connect to RabbitMQ**
```csharp
// Connection details
Host: rabbitmq.example.com
Port: 5672
VirtualHost: /
Username: consumer-service
Password: consumer-password
```

**2. Consume from Queue**
```csharp
// For Email Service: consume from "email.queue"
// For Push Service: consume from "push.queue"

var factory = new ConnectionFactory() { 
    HostName = "rabbitmq.example.com" 
};

using var connection = factory.CreateConnection();
using var channel = connection.CreateModel();

channel.BasicConsume(queue: "email.queue",
                     autoAck: false,
                     consumer: consumer);
```

**3. Process Message and Update Status**
```bash
# After processing notification, update status
curl -X PATCH https://gateway.example.com/v1/notifications/email/{notification_id}/status \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer SERVICE_TOKEN" \
  -d '{
    "status": "delivered",
    "metadata": {
      "delivered_at": "2025-11-12T10:30:15Z"
    }
  }'
```

### Message Format in Queues

**Email Queue Message:**
```json
{
  "notification_id": "550e8400-e29b-41d4-a716-446655440000",
  "user_id": "user-123",
  "notification_type": "email",
  "template_code": "welcome_email",
  "recipient": {
    "email": "user@example.com",
    "name": "John Doe"
  },
  "variables": {
    "user_name": "John Doe",
    "activation_link": "https://app.com/activate/token"
  },
  "priority": 1,
  "metadata": {
    "request_id": "unique-id-12345",
    "trace_id": "0HMVQ9J8F3G4T:00000001",
    "created_at": "2025-11-12T10:30:00Z"
  }
}
```

---

## Ocelot Gateway Configuration

### ocelot.json Structure

Defines routing rules for transparent API proxying:

```json
{
  "Routes": [
    {
      "DownstreamPathTemplate": "/v1/users/{user_id}/contact",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [
        {
          "Host": "user-service.local",
          "Port": 5001
        }
      ],
      "UpstreamPathTemplate": "/gateway/users/{user_id}/contact",
      "UpstreamHttpMethod": [ "Get" ],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": "Bearer",
        "AllowedScopes": []
      },
      "RateLimitOptions": {
        "EnableRateLimiting": true,
        "Period": "1m",
        "Limit": 1000
      }
    }
  ],
  "GlobalConfiguration": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

### Route Configuration Elements

| Element | Description |
|---------|-------------|
| `DownstreamPathTemplate` | Target service path (supports placeholders) |
| `DownstreamScheme` | Protocol: `http` or `https` |
| `DownstreamHostAndPorts` | Target service address(es) |
| `UpstreamPathTemplate` | Client-facing path |
| `UpstreamHttpMethod` | Allowed HTTP methods |
| `AuthenticationOptions` | JWT authentication settings |
| `RateLimitOptions` | Per-route rate limiting |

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

### Docker Deployment

#### Dockerfile (Multi-stage Build)

The project includes an optimized multi-stage `Dockerfile`:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["NotificationGateway.csproj", "."]
RUN dotnet restore "NotificationGateway.csproj"
COPY . .
WORKDIR "/src"
RUN dotnet build "NotificationGateway.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "NotificationGateway.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "NotificationGateway.dll"]
```

#### Build & Run

**Build Image:**
```bash
docker build -t notification-gateway:v2.0 .
```

**Run Container:**
```bash
docker run -d \
  --name notification-gateway \
  -p 5000:80 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection="Host=postgres;Database=notificationdb;..." \
  -e RabbitMQ__Host=rabbitmq \
  -e RabbitMQ__Username=admin \
  -e RabbitMQ__Password=secret \
  -e Redis__ConnectionString=redis:6379 \
  -e ServiceUrls__UserService=http://user-service:5001 \
  notification-gateway:v2.0
```

#### Docker Compose (Production-Ready)

**docker-compose.yml:**
```yaml
version: '3.8'

services:
  postgres:
    image: postgres:15
    container_name: notification-postgres
    environment:
      POSTGRES_DB: notificationdb
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
    volumes:
      - postgres-data:/var/lib/postgresql/data
    ports:
      - "5432:5432"
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U postgres"]
      interval: 10s
      timeout: 5s
      retries: 5
    networks:
      - notification-network

  redis:
    image: redis:7-alpine
    container_name: notification-redis
    command: redis-server --appendonly yes
    volumes:
      - redis-data:/data
    ports:
      - "6379:6379"
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 10s
      timeout: 3s
      retries: 5
    networks:
      - notification-network

  rabbitmq:
    image: rabbitmq:3-management-alpine
    container_name: notification-rabbitmq
    environment:
      RABBITMQ_DEFAULT_USER: ${RABBITMQ_USER}
      RABBITMQ_DEFAULT_PASS: ${RABBITMQ_PASS}
    volumes:
      - rabbitmq-data:/var/lib/rabbitmq
    ports:
      - "5672:5672"
      - "15672:15672"
    healthcheck:
      test: ["CMD", "rabbitmq-diagnostics", "ping"]
      interval: 10s
      timeout: 5s
      retries: 5
    networks:
      - notification-network

  gateway:
    build:
      context: .
      dockerfile: Dockerfile
    container_name: notification-gateway
    depends_on:
      postgres:
        condition: service_healthy
      redis:
        condition: service_healthy
      rabbitmq:
        condition: service_healthy
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ConnectionStrings__DefaultConnection: "Host=postgres;Database=notificationdb;Username=postgres;Password=${POSTGRES_PASSWORD}"
      RabbitMQ__Host: rabbitmq
      RabbitMQ__Username: ${RABBITMQ_USER}
      RabbitMQ__Password: ${RABBITMQ_PASS}
      Redis__ConnectionString: redis:6379
      Redis__Enabled: "true"
    ports:
      - "5000:80"
    networks:
      - notification-network
    restart: unless-stopped

volumes:
  postgres-data:
  redis-data:
  rabbitmq-data:

networks:
  notification-network:
    driver: bridge
```

**.env file:**
```env
POSTGRES_PASSWORD=your_secure_postgres_password
RABBITMQ_USER=admin
RABBITMQ_PASS=your_secure_rabbitmq_password
```

**Deploy:**
```bash
docker-compose up -d
```

### Cloud Deployment

#### Heroku

```bash
# Login to Heroku
heroku login

# Create app
heroku create notification-gateway-prod

# Add PostgreSQL addon
heroku addons:create heroku-postgresql:essential-0

# Add Redis addon
heroku addons:create heroku-redis:mini

# Add RabbitMQ addon (CloudAMQP)
heroku addons:create cloudamqp:lemur

# Set environment variables
heroku config:set ASPNETCORE_ENVIRONMENT=Production
heroku config:set Redis__Enabled=true

# Deploy
git push heroku master

# Run migrations
heroku run dotnet ef database update
```

#### Railway

1. Connect GitHub repository
2. Add PostgreSQL, Redis, and RabbitMQ services
3. Set environment variables in Railway dashboard
4. Deploy automatically on git push

#### Azure App Service

```bash
# Create resource group
az group create --name NotificationGateway-RG --location eastus

# Create App Service plan
az appservice plan create \
  --name NotificationGateway-Plan \
  --resource-group NotificationGateway-RG \
  --sku B1 \
  --is-linux

# Create web app
az webapp create \
  --name notification-gateway \
  --resource-group NotificationGateway-RG \
  --plan NotificationGateway-Plan \
  --runtime "DOTNET|8.0"

# Configure connection strings
az webapp config connection-string set \
  --name notification-gateway \
  --resource-group NotificationGateway-RG \
  --connection-string-type SQLAzure \
  --settings DefaultConnection="<your-connection-string>"

# Deploy
az webapp deployment source config \
  --name notification-gateway \
  --resource-group NotificationGateway-RG \
  --repo-url https://github.com/your-repo/notification-gateway \
  --branch main \
  --manual-integration
```

### Environment Variables Reference

| Variable | Description | Example |
|----------|-------------|---------|
| `ASPNETCORE_ENVIRONMENT` | Runtime environment | `Production`, `Development` |
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string | `Host=localhost;Database=db;...` |
| `RabbitMQ__Host` | RabbitMQ hostname | `rabbitmq.example.com` |
| `RabbitMQ__Port` | RabbitMQ port | `5672` |
| `RabbitMQ__Username` | RabbitMQ username | `admin` |
| `RabbitMQ__Password` | RabbitMQ password | `secret123` |
| `Redis__ConnectionString` | Redis connection string | `localhost:6379,password=secret` |
| `Redis__Enabled` | Enable/disable Redis | `true`, `false` |
| `ServiceUrls__UserService` | User Service base URL | `https://user-service.com` |
| `ServiceUrls__TemplateService` | Template Service base URL | `https://template-service.com` |
| `Jwt__SecretKey` | JWT signing secret | `your-256-bit-secret` |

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

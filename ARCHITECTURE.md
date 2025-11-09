# System Architecture - Notification Gateway Service

## High-Level Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                          CLIENT APPLICATIONS                         │
│                    (Web, Mobile, Backend Services)                   │
└───────────────────────────┬─────────────────────────────────────────┘
                            │
                            │ HTTP/HTTPS
                            │
┌───────────────────────────▼─────────────────────────────────────────┐
│                    NOTIFICATION GATEWAY SERVICE                      │
│                         (Port 5000/5132)                             │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                 Ocelot API Gateway Layer                      │  │
│  │  • Routes: /gateway/users/*  → User Service                  │  │
│  │  • Routes: /gateway/templates/* → Template Service           │  │
│  │  • Authentication & Rate Limiting                            │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │           NotificationsController (Custom Logic)              │  │
│  │  • POST /v1/notifications                                     │  │
│  │  • Validates requests                                         │  │
│  │  • Generates trace IDs (idempotency)                         │  │
│  │  • Calls User Service for preferences                        │  │
│  │  • Routes to appropriate queues                              │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                    MassTransit Layer                          │  │
│  │  • Circuit Breaker (trips after 15 failures)                 │  │
│  │  • Retry Logic (exponential backoff, 5 attempts)             │  │
│  │  • Message Publishing to RabbitMQ                            │  │
│  └───────────────────────────────────────────────────────────────┘  │
│  ┌───────────────────────────────────────────────────────────────┐  │
│  │                    Health Checks                              │  │
│  │  • GET /health                                                │  │
│  │  • Monitors: Self, RabbitMQ                                   │  │
│  └───────────────────────────────────────────────────────────────┘  │
└─────────────────┬─────────────────────────┬─────────────────────────┘
                  │                         │
                  │ REST                    │ AMQP
                  │                         │
      ┌───────────▼──────────┐    ┌────────▼──────────────────────────┐
      │   USER SERVICE       │    │      RABBITMQ BROKER              │
      │   (Port 5001)        │    │                                   │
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
│  (Port 5003)      │          │   (Port 5004)       │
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
         │  (Port 5002)        │
         │                     │
         │ • Template storage  │
         │ • Version control   │
         │ • Multi-language    │
         └─────────────────────┘
```

## Request Flow - POST /v1/notifications

```
1. CLIENT
   │
   │ POST /v1/notifications
   │ { user_id, template_key, variables }
   │
   ▼
2. NOTIFICATION GATEWAY
   │
   ├─► Generate TraceId (0HMVQ9J8F3G4T:00000001)
   │
   ├─► Validate Request
   │   │ • Check required fields
   │   │ • [Future] Validate JWT token
   │
   ▼
3. CALL USER SERVICE (Synchronous REST)
   │
   │ GET /v1/users/{user_id}/contact
   │
   ▼
   { email: "user@example.com", 
     prefers_email: true, 
     prefers_push: true }
   │
   ▼
4. ROUTING LOGIC
   │
   ├─► If prefers_email → Route to email.queue
   │
   └─► If prefers_push  → Route to push.queue
   │
   ▼
5. PUBLISH TO RABBITMQ (Asynchronous)
   │
   │ Exchange: notifications.direct
   │ RoutingKey: email.queue | push.queue
   │ Message: { trace_id, user_id, template_key, variables }
   │
   ▼
6. MASSTRANSIT MIDDLEWARE
   │
   ├─► Circuit Breaker Check
   │   │ • Open? → Fail fast
   │   │ • Half-Open? → Try
   │   │ • Closed? → Continue
   │
   ├─► Retry Logic
   │   │ • Attempt 1: Immediate
   │   │ • Attempt 2: Wait 1s
   │   │ • Attempt 3: Wait 3s
   │   │ • Attempt 4: Wait 7s
   │   │ • Attempt 5: Wait 15s
   │   │ • Failed → Dead Letter Queue
   │
   └─► Publish to Exchange
   │
   ▼
7. RETURN TO CLIENT
   │
   │ 202 Accepted
   │ { success: true, 
   │   message: "Notification queued",
   │   data: { trace_id: "..." } }
   │
   ▼
8. BACKGROUND PROCESSING
   │
   ├─► EMAIL SERVICE consumes email.queue
   │   │ • Fetch template
   │   │ • Fill variables
   │   │ • Send via SMTP/SendGrid
   │   │ • Update status
   │
   └─► PUSH SERVICE consumes push.queue
       │ • Validate device token
       │ • Send via FCM/OneSignal
       │ • Update status
```

## Message Flow Diagram

```
┌─────────────────────────────────────────────────────────────────────┐
│                        RabbitMQ Exchange                             │
│                    notifications.direct (Direct)                     │
└──────────┬──────────────────────┬──────────────────┬────────────────┘
           │                      │                  │
           │ email.queue          │ push.queue       │ failed.queue
           │                      │                  │
           ▼                      ▼                  ▼
    ┌──────────────┐      ┌──────────────┐   ┌──────────────┐
    │ email.queue  │      │ push.queue   │   │failed.queue  │
    │              │      │              │   │              │
    │ Durable: Yes │      │ Durable: Yes │   │ Durable: Yes │
    │ Auto-Delete: │      │ Auto-Delete: │   │ Auto-Delete: │
    │   No         │      │   No         │   │   No         │
    └──────┬───────┘      └──────┬───────┘   └──────┬───────┘
           │                     │                   │
           │ Consumed by         │ Consumed by       │ Manual review
           │                     │                   │
    ┌──────▼───────┐      ┌─────▼────────┐   ┌──────▼───────┐
    │ Email Service│      │ Push Service │   │ Admin Panel  │
    │              │      │              │   │              │
    │ • SMTP       │      │ • FCM        │   │ • Retry      │
    │ • SendGrid   │      │ • OneSignal  │   │ • Analyze    │
    │ • Mailgun    │      │ • Web Push   │   │ • Delete     │
    └──────────────┘      └──────────────┘   └──────────────┘
```

## Circuit Breaker States

```
┌─────────────┐
│   CLOSED    │ ◄────────────────┐
│  (Normal)   │                  │
└──────┬──────┘                  │
       │                         │
       │ 15 Failures             │ 5 Minutes passed
       │ in 1 Minute             │ & Service healthy
       │                         │
       ▼                         │
┌─────────────┐           ┌──────┴──────┐
│    OPEN     │──────────►│ HALF-OPEN   │
│ (Failing)   │  Reset    │  (Testing)  │
│             │  Timer    │             │
└─────────────┘           └─────────────┘
       │                         │
       │                         │
       └─────────────────────────┘
         Reject all requests
```

## Retry Strategy

```
Attempt 1: Immediate
  │
  └─► Fail
      │
      ▼
Attempt 2: Wait 1s
  │
  └─► Fail
      │
      ▼
Attempt 3: Wait 3s (1s + 2s delta)
  │
  └─► Fail
      │
      ▼
Attempt 4: Wait 7s (3s + 4s delta)
  │
  └─► Fail
      │
      ▼
Attempt 5: Wait 15s (7s + 8s delta)
  │
  └─► Fail
      │
      ▼
Move to Dead Letter Queue (failed.queue)
```

## Data Flow

```
┌──────────────────────────────────────────────────────────────────┐
│                       API REQUEST                                 │
│ {                                                                 │
│   "user_id": "user-123",                                          │
│   "template_key": "welcome_email",                                │
│   "variables": {                                                  │
│     "name": "John Doe",                                           │
│     "signup_date": "2025-11-09"                                   │
│   }                                                               │
│ }                                                                 │
└──────────────────────────┬───────────────────────────────────────┘
                           │
                           ▼
┌──────────────────────────────────────────────────────────────────┐
│                   RABBITMQ MESSAGE                                │
│ {                                                                 │
│   "trace_id": "0HMVQ9J8F3G4T:00000001",                          │
│   "user_id": "user-123",                                          │
│   "template_key": "welcome_email",                                │
│   "notification_type": "email",                                   │
│   "variables": {                                                  │
│     "name": "John Doe",                                           │
│     "signup_date": "2025-11-09"                                   │
│   },                                                              │
│   "created_at": "2025-11-09T10:30:00Z"                            │
│ }                                                                 │
└──────────────────────────┬───────────────────────────────────────┘
                           │
                           ▼
┌──────────────────────────────────────────────────────────────────┐
│                      EMAIL SERVICE                                │
│ 1. Fetch template from Template Service                          │
│ 2. Replace {{name}} → "John Doe"                                 │
│ 3. Replace {{signup_date}} → "2025-11-09"                         │
│ 4. Send email via SMTP                                            │
│ 5. Update delivery status                                         │
└───────────────────────────────────────────────────────────────────┘
```

## Technology Stack Layers

```
┌────────────────────────────────────────────────────────────┐
│                    PRESENTATION LAYER                       │
│  • REST API (Controllers)                                   │
│  • Swagger/OpenAPI Documentation                            │
│  • JSON snake_case Serialization                            │
└────────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────────┐
│                    APPLICATION LAYER                        │
│  • Ocelot API Gateway (Routing & Proxy)                     │
│  • MassTransit (Message Bus Abstraction)                    │
│  • Health Checks                                            │
└────────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────────┐
│                    INFRASTRUCTURE LAYER                     │
│  • RabbitMQ (Message Broker)                                │
│  • HttpClient (Service Communication)                       │
│  • Logging (Serilog/Console)                                │
└────────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────────┐
│                    CROSS-CUTTING CONCERNS                   │
│  • Circuit Breaker Pattern                                  │
│  • Retry Logic with Exponential Backoff                     │
│  • Correlation IDs (Trace IDs)                              │
│  • Error Handling & Resilience                              │
└────────────────────────────────────────────────────────────┘
```

## Scalability & Deployment

```
                    ┌─────────────────┐
                    │  Load Balancer  │
                    └────────┬────────┘
                             │
           ┌─────────────────┼─────────────────┐
           │                 │                 │
    ┌──────▼──────┐   ┌─────▼──────┐   ┌──────▼──────┐
    │  Gateway    │   │  Gateway   │   │  Gateway    │
    │ Instance 1  │   │ Instance 2 │   │ Instance 3  │
    └──────┬──────┘   └─────┬──────┘   └──────┬──────┘
           │                │                  │
           └────────────────┼──────────────────┘
                            │
                ┌───────────▼────────────┐
                │  RabbitMQ Cluster      │
                │  (3-node cluster)      │
                └───────────┬────────────┘
                            │
           ┌────────────────┼────────────────┐
           │                │                │
    ┌──────▼──────┐  ┌──────▼──────┐  ┌─────▼───────┐
    │   Email     │  │    Push     │  │  Template   │
    │  Service    │  │   Service   │  │   Service   │
    │  (Scaled)   │  │  (Scaled)   │  │  (Scaled)   │
    └─────────────┘  └─────────────┘  └─────────────┘
```



---

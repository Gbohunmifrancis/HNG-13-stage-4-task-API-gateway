# Quick Start Guide - Notification Gateway

## 🚀 Getting Started in 5 Minutes

### Prerequisites Check
- ✅ .NET 8.0 SDK installed
- ⚠️ RabbitMQ (optional for basic testing, required for full functionality)

### Step 1: Clone and Build
```powershell
cd NotificationGateway
dotnet restore
dotnet build
```

### Step 2: Run the Service
```powershell
dotnet run
```

The service will start on:
- **HTTP**: http://localhost:5132 (port may vary)
- **Swagger UI**: http://localhost:5132/swagger

### Step 3: Test the Health Endpoint
```powershell
curl http://localhost:5132/health
```

Expected response:
```json
{
  "status": "Healthy",
  "results": {
    "self": {
      "status": "Healthy"
    }
  }
}
```

## 📝 Testing Without Dependencies

You can test the notification endpoint even without User Service or RabbitMQ running. The service will handle errors gracefully.

### Test Notification Endpoint (Will Fail Gracefully)
```powershell
curl -X POST http://localhost:5132/v1/notifications `
  -H "Content-Type: application/json" `
  -d '{
    "user_id": "test-user-123",
    "template_key": "welcome_email",
    "variables": {
      "name": "John Doe"
    }
  }'
```

Expected response (User Service not available):
```json
{
  "success": false,
  "message": "User not found or user service unavailable.",
  "error": "user_service_error"
}
```

## 🐰 Setting Up RabbitMQ (Full Functionality)

### Option 1: Docker (Recommended)
```powershell
docker run -d --name rabbitmq `
  -p 5672:5672 `
  -p 15672:15672 `
  rabbitmq:3-management
```

### Option 2: Windows Installation
```powershell
# Using Chocolatey
choco install rabbitmq

# Start RabbitMQ
rabbitmq-server
```

### Verify RabbitMQ
- Management UI: http://localhost:15672
- Default credentials: guest/guest

## 🧪 Full System Testing

### 1. Start RabbitMQ
```powershell
docker start rabbitmq
```

### 2. Mock User Service (Simple Response)

Create a simple mock User Service for testing. Save as `MockUserService.ps1`:

```powershell
# Simple HTTP listener to mock User Service
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:5001/")
$listener.Start()

Write-Host "Mock User Service running on http://localhost:5001"
Write-Host "Press Ctrl+C to stop"

while ($listener.IsListening) {
    $context = $listener.GetContext()
    $response = $context.Response
    
    $json = @{
        user_id = "test-user-123"
        email = "test@example.com"
        push_token = "device-token-123"
        prefers_email = $true
        prefers_push = $true
    } | ConvertTo-Json
    
    $buffer = [System.Text.Encoding]::UTF8.GetBytes($json)
    $response.ContentType = "application/json"
    $response.ContentLength64 = $buffer.Length
    $response.StatusCode = 200
    $response.OutputStream.Write($buffer, 0, $buffer.Length)
    $response.Close()
    
    Write-Host "Responded to request: $($context.Request.Url)"
}
```

Run it:
```powershell
powershell -File MockUserService.ps1
```

### 3. Start Notification Gateway
```powershell
cd NotificationGateway
dotnet run
```

### 4. Send Test Notification
```powershell
curl -X POST http://localhost:5132/v1/notifications `
  -H "Content-Type: application/json" `
  -d '{
    "user_id": "test-user-123",
    "template_key": "welcome_email",
    "variables": {
      "name": "John Doe",
      "email": "john@example.com"
    }
  }'
```

Expected success response:
```json
{
  "success": true,
  "message": "Notification request queued successfully.",
  "data": {
    "trace_id": "0HMVQ9J8F3G4T:00000001"
  }
}
```

### 5. Verify in RabbitMQ
Open http://localhost:15672 and check:
- Go to "Queues" tab
- Look for `email.queue` and `push.queue`
- You should see messages queued

## 📊 Monitoring

### View Logs
The application logs to console with correlation IDs:
```
info: NotificationGateway.Controllers.NotificationsController[0]
      Received notification request. TraceId: 0HMVQ9J8F3G4T:00000001
```

### RabbitMQ Dashboard
Monitor message flow at: http://localhost:15672
- Queue lengths
- Message rates
- Consumer status

## 🐛 Common Issues

### Port Already in Use
```
Error: Failed to bind to address http://localhost:5132
```
**Solution**: Change the port in `Properties/launchSettings.json`

### RabbitMQ Connection Warning
```
warn: MassTransit[0] Connection Failed: rabbitmq://localhost/
```
**Solution**: Start RabbitMQ (see above). This is just a warning; the app still runs.

### User Service Error
```
{"success": false, "error": "user_service_error"}
```
**Solution**: Start the mock User Service or update `appsettings.json` to point to your actual User Service.

## 🔧 Configuration

### Change RabbitMQ Host
Edit `appsettings.json`:
```json
{
  "RabbitMQ": {
    "Host": "your-rabbitmq-host",
    "Username": "your-username",
    "Password": "your-password"
  }
}
```

### Change Service URLs
```json
{
  "Services": {
    "UserService": {
      "BaseUrl": "http://your-user-service:5001"
    }
  }
}
```

## 🎯 Next Steps

1. ✅ Service is running
2. ⚠️ Install RabbitMQ for full functionality
3. ⚠️ Set up User Service
4. ⚠️ Set up Email/Push Services to consume queues
5. 📖 Read the full [README.md](README.md) for details

## 📚 API Documentation

- **Swagger UI**: http://localhost:5132/swagger
- **Health Check**: http://localhost:5132/health
- **Create Notification**: POST http://localhost:5132/v1/notifications

## 🤝 Need Help?

- Check the main [README.md](README.md)
- Review logs for trace IDs
- Verify all services are running
- Check RabbitMQ management UI

---

**Happy coding! 🎉**

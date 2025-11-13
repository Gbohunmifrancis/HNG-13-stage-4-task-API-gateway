using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using MassTransit;
using System.Text.Json;
using NotificationGateway.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NotificationGateway.Data;
using NotificationGateway.Services;
using NotificationGateway.Handlers;
using AspNetCoreRateLimit;

var builder = WebApplication.CreateBuilder(args);

// 0. Add Database Context
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 1. Add Ocelot configuration
builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);
builder.Services.AddOcelot(builder.Configuration);

// 2. Configure JSON serialization with snake_case
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

// 3. Configure MassTransit for RabbitMQ message publishing (optional)
var useRabbitMq = builder.Configuration.GetValue<bool>("RabbitMQ:Enabled", false);

if (useRabbitMq)
{
    builder.Services.AddMassTransit(x =>
    {
        x.UsingRabbitMq((context, cfg) =>
        {
            // Get RabbitMQ configuration from appsettings
            var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
            var rabbitMqVHost = builder.Configuration["RabbitMQ:VirtualHost"] ?? "/";
            var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
            var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] ?? "guest";

            // Configure RabbitMQ host
            cfg.Host(rabbitMqHost, rabbitMqVHost, h =>
            {
                h.Username(rabbitMqUser);
                h.Password(rabbitMqPass);
            });

            // Define the "notifications.direct" exchange
            cfg.Message<INotificationMessage>(e => e.SetEntityName("notifications.direct"));
            cfg.Publish<INotificationMessage>(e => 
            {
                e.ExchangeType = "direct";
            });

            // Configure retry policy (exponential backoff)
            cfg.UseMessageRetry(r => r.Exponential(
                retryLimit: 5,
                minInterval: TimeSpan.FromSeconds(1),
                maxInterval: TimeSpan.FromSeconds(30),
                intervalDelta: TimeSpan.FromSeconds(2)
            ));

            // Configure circuit breaker
            cfg.UseCircuitBreaker(cb =>
            {
                cb.TrackingPeriod = TimeSpan.FromMinutes(1);
                cb.TripThreshold = 15;
                cb.ActiveThreshold = 10;
                cb.ResetInterval = TimeSpan.FromMinutes(5);
            });
        });
    });
}
else
{
    // Use in-memory transport for testing without RabbitMQ
    builder.Services.AddMassTransit(x =>
    {
        x.UsingInMemory((context, cfg) =>
        {
            cfg.ConfigureEndpoints(context);
        });
    });
}

// 4. Configure Redis
var redisEnabled = builder.Configuration.GetValue<bool>("Redis:Enabled", false);

if (redisEnabled)
{
    var redisConfig = new StackExchange.Redis.ConfigurationOptions
    {
        EndPoints = { { builder.Configuration["Redis:Host"] ?? "localhost", 
                       builder.Configuration.GetValue<int>("Redis:Port", 6379) } },
        User = builder.Configuration["Redis:User"],
        Password = builder.Configuration["Redis:Password"],
        AbortOnConnectFail = builder.Configuration.GetValue<bool>("Redis:AbortOnConnectFail", false),
        ConnectTimeout = builder.Configuration.GetValue<int>("Redis:ConnectTimeout", 5000),
        SyncTimeout = builder.Configuration.GetValue<int>("Redis:SyncTimeout", 5000),
        Ssl = true,
        SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13
    };

    var multiplexer = StackExchange.Redis.ConnectionMultiplexer.Connect(redisConfig);
    builder.Services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(multiplexer);
    builder.Services.AddSingleton<ICacheService, RedisCacheService>();
    
    Console.WriteLine("✅ Redis configured successfully");
}
else
{
    // Add a null cache service if Redis is disabled
    builder.Services.AddSingleton<ICacheService, NullCacheService>();
    Console.WriteLine("⚠️ Redis is disabled, using NullCacheService");
}

// 5. Add Custom Services
builder.Services.AddScoped<IIdempotencyService, IdempotencyService>();
builder.Services.AddScoped<INotificationStatusService, NotificationStatusService>();
builder.Services.AddSingleton<ICircuitBreakerService, CircuitBreakerService>();
builder.Services.AddSingleton<IServiceTokenManager, ServiceTokenManager>();

// 4a. Add Service Auth Handler
builder.Services.AddTransient<ServiceAuthHandler>();

// 5. Add Rate Limiting
builder.Services.AddMemoryCache();
builder.Services.Configure<IpRateLimitOptions>(builder.Configuration.GetSection("IpRateLimiting"));
builder.Services.AddSingleton<IIpPolicyStore, MemoryCacheIpPolicyStore>();
builder.Services.AddSingleton<IRateLimitCounterStore, MemoryCacheRateLimitCounterStore>();
builder.Services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();
builder.Services.AddSingleton<IProcessingStrategy, AsyncKeyLockProcessingStrategy>();

// 6. Add HttpClientFactory with Service Authentication
// UserService client - for service-to-service calls (uses service token)
builder.Services.AddHttpClient("UserService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:UserService"] ?? "http://localhost:5001");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.AddHttpMessageHandler<ServiceAuthHandler>();

// UserServiceDirect client - for user-authenticated calls (forward user's token)
builder.Services.AddHttpClient("UserServiceDirect", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:UserService"] ?? "http://localhost:5001");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});

builder.Services.AddHttpClient("TemplateService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:TemplateService"] ?? "http://localhost:5002");
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.AddHttpMessageHandler<ServiceAuthHandler>();

// 7. Add Health Checks
var healthChecks = builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy())
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection") ?? "", name: "database");

// Add Redis health check if Redis is enabled
if (redisEnabled)
{
    healthChecks.AddRedis(
        builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379",
        name: "redis",
        timeout: TimeSpan.FromSeconds(5));
}

// Only add RabbitMQ health check if RabbitMQ is enabled
if (useRabbitMq)
{
    healthChecks.AddRabbitMQ(
        sp => 
        {
            var factory = new RabbitMQ.Client.ConnectionFactory
            {
                Uri = new Uri(builder.Configuration["RabbitMQ:ConnectionString"] 
                    ?? "amqp://guest:guest@localhost:5672/")
            };
            return factory.CreateConnectionAsync().GetAwaiter().GetResult();
        },
        name: "rabbitmq",
        timeout: TimeSpan.FromSeconds(3));
}

// 8. Configure JWT Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwtSettings = builder.Configuration.GetSection("Jwt");
    var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey is not configured");
    
    options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
    {
        ValidateIssuer = false, // Allow tokens from User Service with different issuer
        ValidateAudience = false, // Allow tokens from User Service with different audience
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(secretKey)),
        ClockSkew = TimeSpan.FromMinutes(5),
        // Map common claim types
        NameClaimType = "user_id", // User Service uses "user_id" in JWT
        RoleClaimType = "role",
        // Try multiple claim types for user_id
        RequireExpirationTime = true,
        RequireSignedTokens = true
    };
    
    // Add detailed logging for debugging
    options.IncludeErrorDetails = true;
    options.SaveToken = true;
    
    options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            // Extract token from Authorization header or query string
            var token = context.Request.Headers["Authorization"].FirstOrDefault()?.Split(" ").Last();
            
            if (string.IsNullOrEmpty(token))
            {
                token = context.Request.Query["access_token"].FirstOrDefault();
            }
            
            if (!string.IsNullOrEmpty(token))
            {
                context.Token = token;
            }
            
            return Task.CompletedTask;
        },
        OnAuthenticationFailed = context =>
        {
            var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogWarning("Authentication failed: {Error}", context.Exception.Message);
            
            // Don't write response here, let OnChallenge handle it
            return Task.CompletedTask;
        },
        OnChallenge = context =>
        {
            // Skip default behavior
            context.HandleResponse();
            
            var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
            
            // Check if we have an Authorization header at all
            var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
            
            if (string.IsNullOrEmpty(authHeader))
            {
                logger.LogWarning("Authentication challenge: No Authorization header provided");
            }
            else
            {
                logger.LogWarning("Authentication challenge: Invalid token provided");
            }
            
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            
            var errorResponse = System.Text.Json.JsonSerializer.Serialize(new
            {
                success = false,
                message = "Authentication required. Please provide a valid access token.",
                error = "unauthorized",
                hint = "Include your JWT token in the Authorization header as: Bearer <your-token>"
            });
            
            return context.Response.WriteAsync(errorResponse);
        },
        OnForbidden = context =>
        {
            var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogWarning("Access forbidden for user");
            
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            
            var errorResponse = System.Text.Json.JsonSerializer.Serialize(new
            {
                success = false,
                message = "Access forbidden. You don't have permission to access this resource.",
                error = "forbidden"
            });
            
            return context.Response.WriteAsync(errorResponse);
        },
        OnTokenValidated = context =>
        {
            var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
            
            // Log all claims for debugging
            if (context.Principal?.Claims != null)
            {
                var claims = string.Join(", ", context.Principal.Claims.Select(c => $"{c.Type}={c.Value}"));
                logger.LogInformation("Token validated. Claims: {Claims}", claims);
                
                // Try to find user_id in various claim types
                var userId = context.Principal.FindFirst("user_id")?.Value 
                    ?? context.Principal.FindFirst("sub")?.Value
                    ?? context.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    
                if (!string.IsNullOrEmpty(userId))
                {
                    logger.LogInformation("Token validated for user: {UserId}", userId);
                }
                else
                {
                    logger.LogWarning("Token validated but no user_id claim found");
                }
            }
            
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// 9. Add standard services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Notification Gateway API",
        Version = "v1",
        Description = "API Gateway for Distributed Notification System - Routes notification requests to message queues"
    });

    // Add JWT Authentication to Swagger
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// 8. Configure CORS (adjust for production)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Run Database Migrations & Initialize Service Token
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
        app.Logger.LogInformation("Database migrations applied successfully");

        // Initialize service token
        var tokenManager = services.GetRequiredService<IServiceTokenManager>();
        await tokenManager.RefreshTokenAsync();
        app.Logger.LogInformation("Service token initialized successfully");
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "An error occurred during startup initialization");
    }
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Notification Gateway API v1");
    });
}

// Add Rate Limiting Middleware
app.UseIpRateLimiting();
app.UseSwagger();
app.UseHttpsRedirection();
app.UseCors("AllowAll");

// Use routing to determine which middleware to use
app.UseRouting();
app.UseSwaggerUI();
// Enable authentication and authorization
app.UseAuthentication();
app.UseAuthorization();

app.UseEndpoints(endpoints =>
{
    // Map health check endpoint
    endpoints.MapHealthChecks("/health");
    
    // Map custom controllers (these take precedence over Ocelot)
    endpoints.MapControllers();
});

// Use Ocelot middleware for proxying (handles routes defined in ocelot.json)
// Only routes that don't match the above will reach Ocelot
await app.UseOcelot();

app.Run();

using Microsoft.EntityFrameworkCore;
using NotificationGateway.Data;
using NotificationGateway.Data.Models;

namespace NotificationGateway.Services;

public interface IIdempotencyService
{
    Task<(bool isDuplicate, Guid? notificationId)> CheckIdempotencyAsync(string requestId);
    Task<NotificationRecord?> GetByRequestIdAsync(string requestId);
}

public class IdempotencyService : IIdempotencyService
{
    private readonly ApplicationDbContext _context;
    private readonly ICacheService _cache;
    private readonly ILogger<IdempotencyService> _logger;
    private readonly IConfiguration _configuration;

    public IdempotencyService(
        ApplicationDbContext context,
        ICacheService cache,
        IConfiguration configuration,
        ILogger<IdempotencyService> logger)
    {
        _context = context;
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<(bool isDuplicate, Guid? notificationId)> CheckIdempotencyAsync(string requestId)
    {
        try
        {
            var cacheKey = $"idempotency:{requestId}";
            
            // 1. Check Redis cache first (fast path)
            var cachedId = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedId) && Guid.TryParse(cachedId, out var cachedNotificationId))
            {
                _logger.LogInformation("Duplicate request detected in cache. RequestId: {RequestId}, NotificationId: {NotificationId}",
                    requestId, cachedNotificationId);
                return (true, cachedNotificationId);
            }

            // 2. Check database (slower path)
            var existingRecord = await _context.NotificationRecords
                .FirstOrDefaultAsync(n => n.RequestId == requestId);

            if (existingRecord != null)
            {
                _logger.LogInformation("Duplicate request detected in database. RequestId: {RequestId}, NotificationId: {NotificationId}",
                    requestId, existingRecord.Id);
                
                // Cache the result for future checks
                var ttl = TimeSpan.FromSeconds(_configuration.GetValue<int>("Redis:CacheTTL:IdempotencyKey", 3600));
                await _cache.SetStringAsync(cacheKey, existingRecord.Id.ToString(), ttl);
                
                return (true, existingRecord.Id);
            }

            return (false, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking idempotency for key: {RequestId}", requestId);
            throw;
        }
    }

    public async Task<NotificationRecord?> GetByRequestIdAsync(string requestId)
    {
        return await _context.NotificationRecords
            .FirstOrDefaultAsync(n => n.RequestId == requestId);
    }
}

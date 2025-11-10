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
    private readonly ILogger<IdempotencyService> _logger;

    public IdempotencyService(ApplicationDbContext context, ILogger<IdempotencyService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<(bool isDuplicate, Guid? notificationId)> CheckIdempotencyAsync(string requestId)
    {
        try
        {
            var existingRecord = await _context.NotificationRecords
                .FirstOrDefaultAsync(n => n.RequestId == requestId);

            if (existingRecord != null)
            {
                _logger.LogInformation("Duplicate request detected. RequestId: {RequestId}, NotificationId: {NotificationId}",
                    requestId, existingRecord.Id);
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

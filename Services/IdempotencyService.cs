using Microsoft.EntityFrameworkCore;
using NotificationGateway.Data;
using NotificationGateway.Data.Models;

namespace NotificationGateway.Services;

public interface IIdempotencyService
{
    Task<(bool isDuplicate, Guid? notificationId)> CheckIdempotencyAsync(string idempotencyKey);
    Task<NotificationRecord?> GetByIdempotencyKeyAsync(string idempotencyKey);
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

    public async Task<(bool isDuplicate, Guid? notificationId)> CheckIdempotencyAsync(string idempotencyKey)
    {
        try
        {
            var existingRecord = await _context.NotificationRecords
                .FirstOrDefaultAsync(n => n.IdempotencyKey == idempotencyKey);

            if (existingRecord != null)
            {
                _logger.LogInformation("Duplicate request detected. IdempotencyKey: {IdempotencyKey}, NotificationId: {NotificationId}",
                    idempotencyKey, existingRecord.Id);
                return (true, existingRecord.Id);
            }

            return (false, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking idempotency for key: {IdempotencyKey}", idempotencyKey);
            throw;
        }
    }

    public async Task<NotificationRecord?> GetByIdempotencyKeyAsync(string idempotencyKey)
    {
        return await _context.NotificationRecords
            .FirstOrDefaultAsync(n => n.IdempotencyKey == idempotencyKey);
    }
}

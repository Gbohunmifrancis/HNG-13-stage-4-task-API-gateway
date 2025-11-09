using Microsoft.EntityFrameworkCore;
using NotificationGateway.Data;
using NotificationGateway.Data.Models;
using System.Text.Json;

namespace NotificationGateway.Services;

public interface INotificationStatusService
{
    Task<NotificationRecord> CreateNotificationRecordAsync(
        string userId, 
        string templateKey, 
        string channel,
        Dictionary<string, string>? variables,
        string idempotencyKey,
        string correlationId);
    
    Task UpdateStatusAsync(Guid notificationId, string status, string? errorMessage = null);
    Task<NotificationRecord?> GetNotificationAsync(Guid notificationId);
    Task<List<NotificationRecord>> GetUserNotificationsAsync(string userId, int page = 1, int limit = 20);
    Task<int> GetTotalUserNotificationsAsync(string userId);
}

public class NotificationStatusService : INotificationStatusService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<NotificationStatusService> _logger;

    public NotificationStatusService(ApplicationDbContext context, ILogger<NotificationStatusService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<NotificationRecord> CreateNotificationRecordAsync(
        string userId,
        string templateKey,
        string channel,
        Dictionary<string, string>? variables,
        string idempotencyKey,
        string correlationId)
    {
        var record = new NotificationRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TemplateKey = templateKey,
            Channel = channel,
            IdempotencyKey = idempotencyKey,
            Variables = variables != null ? JsonSerializer.Serialize(variables) : null,
            Status = "pending",
            CorrelationId = correlationId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.NotificationRecords.Add(record);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created notification record. Id: {NotificationId}, UserId: {UserId}, Channel: {Channel}",
            record.Id, userId, channel);

        return record;
    }

    public async Task UpdateStatusAsync(Guid notificationId, string status, string? errorMessage = null)
    {
        var record = await _context.NotificationRecords.FindAsync(notificationId);
        if (record == null)
        {
            _logger.LogWarning("Notification record not found for update. Id: {NotificationId}", notificationId);
            return;
        }

        record.Status = status;
        record.UpdatedAt = DateTime.UtcNow;
        record.ErrorMessage = errorMessage;

        if (status == "queued")
        {
            // Message has been successfully queued
        }
        else if (status == "sent")
        {
            record.SentAt = DateTime.UtcNow;
        }
        else if (status == "delivered")
        {
            record.DeliveredAt = DateTime.UtcNow;
        }
        else if (status == "failed")
        {
            record.RetryCount++;
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("Updated notification status. Id: {NotificationId}, Status: {Status}",
            notificationId, status);
    }

    public async Task<NotificationRecord?> GetNotificationAsync(Guid notificationId)
    {
        return await _context.NotificationRecords.FindAsync(notificationId);
    }

    public async Task<List<NotificationRecord>> GetUserNotificationsAsync(string userId, int page = 1, int limit = 20)
    {
        return await _context.NotificationRecords
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<int> GetTotalUserNotificationsAsync(string userId)
    {
        return await _context.NotificationRecords
            .Where(n => n.UserId == userId)
            .CountAsync();
    }
}

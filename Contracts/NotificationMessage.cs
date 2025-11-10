using NotificationGateway.Models;

namespace NotificationGateway.Contracts;

/// <summary>
/// Concrete implementation of notification message contract
/// Published to RabbitMQ queues
/// </summary>
public class NotificationMessage : INotificationMessage
{
    public string TraceId { get; set; } = string.Empty;
    public string NotificationId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public UserData Variables { get; set; } = null!;
    public string NotificationType { get; set; } = string.Empty;
    public int Priority { get; set; } = 0;
    public Dictionary<string, object>? Metadata { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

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
    public string TemplateKey { get; set; } = string.Empty;
    public Dictionary<string, string> Variables { get; set; } = new();
    public string NotificationType { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

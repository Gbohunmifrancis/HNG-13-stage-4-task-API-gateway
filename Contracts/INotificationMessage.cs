using NotificationGateway.Models;

namespace NotificationGateway.Contracts;

/// <summary>
/// Message contract for RabbitMQ notification messages
/// This interface defines the structure published to the message queue
/// </summary>
public interface INotificationMessage
{
    /// <summary>
    /// Unique trace ID for correlation and tracking
    /// </summary>
    string TraceId { get; }

    /// <summary>
    /// Notification database record ID for status updates
    /// </summary>
    string NotificationId { get; }

    /// <summary>
    /// User ID to send notification to
    /// </summary>
    string UserId { get; }

    /// <summary>
    /// Template code identifier (can be string or path)
    /// </summary>
    string TemplateCode { get; }

    /// <summary>
    /// User data containing name, link, and optional meta
    /// </summary>
    UserData Variables { get; }

    /// <summary>
    /// Type of notification (email or push)
    /// </summary>
    string NotificationType { get; }

    /// <summary>
    /// Priority of the notification
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// Optional metadata
    /// </summary>
    Dictionary<string, object>? Metadata { get; }

    /// <summary>
    /// Timestamp when the message was created
    /// </summary>
    DateTime CreatedAt { get; }
}

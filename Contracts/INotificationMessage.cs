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
    /// Template key identifier
    /// </summary>
    string TemplateKey { get; }

    /// <summary>
    /// Template variables for substitution
    /// </summary>
    Dictionary<string, string> Variables { get; }

    /// <summary>
    /// Type of notification (email, push, or sms)
    /// </summary>
    string NotificationType { get; }

    /// <summary>
    /// Timestamp when the message was created
    /// </summary>
    DateTime CreatedAt { get; }
}

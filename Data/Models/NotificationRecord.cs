using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NotificationGateway.Data.Models;

[Table("notification_records")]
public class NotificationRecord
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [Column("request_id")]
    [MaxLength(255)]
    public string RequestId { get; set; } = string.Empty;

    [Required]
    [Column("user_id")]
    [MaxLength(255)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [Column("template_code")]
    [MaxLength(255)]
    public string TemplateCode { get; set; } = string.Empty;

    [Required]
    [Column("notification_type")]
    [MaxLength(50)]
    public string NotificationType { get; set; } = "email"; // email, push

    [Column("status")]
    [MaxLength(50)]
    public string Status { get; set; } = "pending"; // pending, delivered, failed

    [Column("priority")]
    public int Priority { get; set; } = 0;

    [Column("variables", TypeName = "jsonb")]
    public string? Variables { get; set; }

    [Column("metadata", TypeName = "jsonb")]
    public string? Metadata { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("retry_count")]
    public int RetryCount { get; set; } = 0;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("delivered_at")]
    public DateTime? DeliveredAt { get; set; }

    [Column("correlation_id")]
    [MaxLength(255)]
    public string? CorrelationId { get; set; }
}

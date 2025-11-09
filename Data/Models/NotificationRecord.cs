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
    [Column("idempotency_key")]
    [MaxLength(255)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Required]
    [Column("user_id")]
    [MaxLength(255)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [Column("template_key")]
    [MaxLength(255)]
    public string TemplateKey { get; set; } = string.Empty;

    [Column("channel")]
    [MaxLength(50)]
    public string Channel { get; set; } = "email"; // email, push, sms

    [Column("status")]
    [MaxLength(50)]
    public string Status { get; set; } = "pending"; // pending, queued, sent, delivered, failed

    [Column("variables", TypeName = "jsonb")]
    public string? Variables { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("retry_count")]
    public int RetryCount { get; set; } = 0;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("sent_at")]
    public DateTime? SentAt { get; set; }

    [Column("delivered_at")]
    public DateTime? DeliveredAt { get; set; }

    [Column("correlation_id")]
    [MaxLength(255)]
    public string? CorrelationId { get; set; }
}

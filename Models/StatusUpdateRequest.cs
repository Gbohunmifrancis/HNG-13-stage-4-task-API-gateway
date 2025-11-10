using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Request model for updating notification status
/// </summary>
public class StatusUpdateRequest
{
    [Required(ErrorMessage = "notification_id is required")]
    [JsonPropertyName("notification_id")]
    public string NotificationId { get; set; } = string.Empty;

    [Required(ErrorMessage = "status is required")]
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("timestamp")]
    public DateTime? Timestamp { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

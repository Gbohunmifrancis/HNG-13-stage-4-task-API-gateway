using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Request model for creating a notification
/// </summary>
public class NotificationRequest
{
    [Required(ErrorMessage = "notification_type is required")]
    [JsonPropertyName("notification_type")]
    public NotificationType NotificationType { get; set; }

    [Required(ErrorMessage = "user_id is required")]
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "template_code is required")]
    [JsonPropertyName("template_code")]
    public string TemplateCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "variables is required")]
    [JsonPropertyName("variables")]
    public UserData Variables { get; set; } = null!;

    [Required(ErrorMessage = "request_id is required")]
    [JsonPropertyName("request_id")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public int Priority { get; set; } = 0;

    [JsonPropertyName("metadata")]
    public Dictionary<string, object>? Metadata { get; set; }
}

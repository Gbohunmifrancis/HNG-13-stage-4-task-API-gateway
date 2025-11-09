using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Request model for creating a notification
/// </summary>
public class NotificationRequest
{
    [Required(ErrorMessage = "user_id is required")]
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "template_key is required")]
    [JsonPropertyName("template_key")]
    public string TemplateKey { get; set; } = string.Empty;

    [JsonPropertyName("channel")]
    public string Channel { get; set; } = "email"; // email, push, sms

    [JsonPropertyName("variables")]
    public Dictionary<string, string>? Variables { get; set; }

    [JsonPropertyName("idempotency_key")]
    public string? IdempotencyKey { get; set; }
}

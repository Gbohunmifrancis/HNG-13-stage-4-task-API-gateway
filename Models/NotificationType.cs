using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Enum for notification types
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationType
{
    [JsonPropertyName("email")]
    Email,
    
    [JsonPropertyName("push")]
    Push
}

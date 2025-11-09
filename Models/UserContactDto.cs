using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// User contact information and preferences from User Service
/// </summary>
public class UserContactDto
{
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = string.Empty;
    
    [JsonPropertyName("email")]
    public string? Email { get; set; }
    
    [JsonPropertyName("push_token")]
    public string? PushToken { get; set; }
    
    [JsonPropertyName("prefers_email")]
    public bool PrefersEmail { get; set; } = true;
    
    [JsonPropertyName("prefers_push")]
    public bool PrefersPush { get; set; } = true;
}

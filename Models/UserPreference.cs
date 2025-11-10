using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// User notification preferences
/// </summary>
public class UserPreference
{
    [JsonPropertyName("email")]
    public bool Email { get; set; } = true;

    [JsonPropertyName("push")]
    public bool Push { get; set; } = true;
}

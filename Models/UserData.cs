using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// User data for notification variables
/// </summary>
public class UserData
{
    [Required(ErrorMessage = "name is required")]
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "link is required")]
    [JsonPropertyName("link")]
    [Url(ErrorMessage = "link must be a valid URL")]
    public string Link { get; set; } = string.Empty;

    [JsonPropertyName("meta")]
    public Dictionary<string, object>? Meta { get; set; }
}

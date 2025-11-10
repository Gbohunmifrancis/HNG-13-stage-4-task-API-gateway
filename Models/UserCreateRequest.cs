using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Request model for creating a new user
/// </summary>
public class UserCreateRequest
{
    [Required(ErrorMessage = "name is required")]
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "email is required")]
    [EmailAddress(ErrorMessage = "email must be a valid email address")]
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("push_token")]
    public string? PushToken { get; set; }

    [Required(ErrorMessage = "preferences is required")]
    [JsonPropertyName("preferences")]
    public UserPreference Preferences { get; set; } = null!;

    [Required(ErrorMessage = "password is required")]
    [JsonPropertyName("password")]
    [MinLength(8, ErrorMessage = "password must be at least 8 characters")]
    public string Password { get; set; } = string.Empty;
}

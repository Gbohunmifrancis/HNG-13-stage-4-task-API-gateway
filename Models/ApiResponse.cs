using System.Text.Json.Serialization;

namespace NotificationGateway.Models;

/// <summary>
/// Standard API response wrapper
/// </summary>
public class ApiResponse<T>
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }
    
    [JsonPropertyName("data")]
    public T? Data { get; set; }
    
    [JsonPropertyName("error")]
    public string? Error { get; set; }
    
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
    
    [JsonPropertyName("meta")]
    public PaginationMeta? Meta { get; set; }
}

/// <summary>
/// Pagination metadata for list responses
/// </summary>
public class PaginationMeta
{
    [JsonPropertyName("total")]
    public int Total { get; set; }
    
    [JsonPropertyName("limit")]
    public int Limit { get; set; }
    
    [JsonPropertyName("page")]
    public int Page { get; set; }
    
    [JsonPropertyName("total_pages")]
    public int TotalPages { get; set; }
    
    [JsonPropertyName("has_next")]
    public bool HasNext { get; set; }
    
    [JsonPropertyName("has_previous")]
    public bool HasPrevious { get; set; }
}

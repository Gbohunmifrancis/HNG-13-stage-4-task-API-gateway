namespace NotificationGateway.Services;

/// <summary>
/// Extension methods for cache service
/// </summary>
public static class CacheServiceExtensions
{
    public static class CacheKeys
    {
        public const string UserPreferencesPrefix = "user:preferences:";
        public const string IdempotencyPrefix = "idempotency:";
        public const string RateLimitPrefix = "ratelimit:";
        
        public static string UserPreferences(string userId) => $"{UserPreferencesPrefix}{userId}";
        public static string Idempotency(string requestId) => $"{IdempotencyPrefix}{requestId}";
        public static string RateLimit(string identifier) => $"{RateLimitPrefix}{identifier}";
    }
    
    /// <summary>
    /// Get user preferences with proper cache key
    /// </summary>
    public static Task<T?> GetUserPreferencesAsync<T>(this ICacheService cache, string userId)
    {
        return cache.GetAsync<T>(CacheKeys.UserPreferences(userId));
    }
    
    /// <summary>
    /// Set user preferences with default TTL
    /// </summary>
    public static Task SetUserPreferencesAsync<T>(this ICacheService cache, string userId, T value, TimeSpan? expiry = null)
    {
        var ttl = expiry ?? TimeSpan.FromMinutes(5);
        return cache.SetAsync(CacheKeys.UserPreferences(userId), value, ttl);
    }
}

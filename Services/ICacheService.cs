namespace NotificationGateway.Services;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key);
    Task<string?> GetStringAsync(string key);
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);
    Task SetStringAsync(string key, string value, TimeSpan? expiry = null);
    Task<bool> ExistsAsync(string key);
    Task<bool> RemoveAsync(string key);
    Task<long> RemoveByPatternAsync(string pattern);
    Task<TimeSpan?> GetTtlAsync(string key);
}

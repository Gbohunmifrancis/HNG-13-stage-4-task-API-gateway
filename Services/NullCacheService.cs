namespace NotificationGateway.Services;

/// <summary>
/// Null object pattern implementation for ICacheService when Redis is disabled
/// </summary>
public class NullCacheService : ICacheService
{
    public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);

    public Task<string?> GetStringAsync(string key) => Task.FromResult<string?>(null);

    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null) => Task.CompletedTask;

    public Task SetStringAsync(string key, string value, TimeSpan? expiry = null) => Task.CompletedTask;

    public Task<bool> ExistsAsync(string key) => Task.FromResult(false);

    public Task<bool> RemoveAsync(string key) => Task.FromResult(false);

    public Task<long> RemoveByPatternAsync(string pattern) => Task.FromResult(0L);

    public Task<TimeSpan?> GetTtlAsync(string key) => Task.FromResult<TimeSpan?>(null);
}

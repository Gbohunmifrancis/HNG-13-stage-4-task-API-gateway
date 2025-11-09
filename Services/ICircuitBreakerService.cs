namespace NotificationGateway.Services;

/// <summary>
/// Service for executing operations with circuit breaker protection
/// </summary>
public interface ICircuitBreakerService
{
    /// <summary>
    /// Execute an async operation with circuit breaker protection
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<Task<T>> operation, string serviceName);
}

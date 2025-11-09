using Polly;
using Polly.CircuitBreaker;

namespace NotificationGateway.Services;

/// <summary>
/// Implementation of circuit breaker service using Polly
/// </summary>
public class CircuitBreakerService : ICircuitBreakerService
{
    private readonly ILogger<CircuitBreakerService> _logger;
    private readonly Dictionary<string, AsyncCircuitBreakerPolicy> _circuitBreakers;

    public CircuitBreakerService(ILogger<CircuitBreakerService> logger)
    {
        _logger = logger;
        _circuitBreakers = new Dictionary<string, AsyncCircuitBreakerPolicy>();
    }

    /// <summary>
    /// Get or create circuit breaker for a service
    /// </summary>
    private AsyncCircuitBreakerPolicy GetCircuitBreaker(string serviceName)
    {
        if (!_circuitBreakers.ContainsKey(serviceName))
        {
            var circuitBreaker = Policy
                .Handle<HttpRequestException>()
                .Or<TaskCanceledException>()
                .CircuitBreakerAsync(
                    exceptionsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromSeconds(30),
                    onBreak: (exception, duration) =>
                    {
                        _logger.LogWarning(
                            "Circuit breaker opened for {ServiceName}. Duration: {Duration}s. Exception: {Exception}",
                            serviceName, duration.TotalSeconds, exception.Message);
                    },
                    onReset: () =>
                    {
                        _logger.LogInformation(
                            "Circuit breaker reset for {ServiceName}",
                            serviceName);
                    },
                    onHalfOpen: () =>
                    {
                        _logger.LogInformation(
                            "Circuit breaker half-open for {ServiceName}. Testing if service is available.",
                            serviceName);
                    });

            _circuitBreakers[serviceName] = circuitBreaker;
        }

        return _circuitBreakers[serviceName];
    }

    /// <summary>
    /// Execute an async operation with circuit breaker protection
    /// </summary>
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, string serviceName)
    {
        var circuitBreaker = GetCircuitBreaker(serviceName);

        try
        {
            return await circuitBreaker.ExecuteAsync(operation);
        }
        catch (BrokenCircuitException ex)
        {
            _logger.LogError(
                "Circuit breaker is open for {ServiceName}. Service is unavailable.",
                serviceName);
            throw new InvalidOperationException(
                $"Service {serviceName} is currently unavailable due to repeated failures.", ex);
        }
    }
}

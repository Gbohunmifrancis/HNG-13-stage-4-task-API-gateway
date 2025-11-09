using NotificationGateway.Services;

namespace NotificationGateway.Handlers;

public class ServiceAuthHandler : DelegatingHandler
{
    private readonly IServiceTokenManager _tokenManager;
    private readonly ILogger<ServiceAuthHandler> _logger;

    public ServiceAuthHandler(IServiceTokenManager tokenManager, ILogger<ServiceAuthHandler> logger)
    {
        _tokenManager = tokenManager;
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, 
        CancellationToken cancellationToken)
    {
        try
        {
            // Get service token
            var token = await _tokenManager.GetServiceTokenAsync();
            
            // Add authorization header
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            
            // Add service identification headers
            request.Headers.Add("X-Service-Name", "NotificationGateway");
            
            // Add trace ID if exists in request
            if (request.Headers.Contains("X-Trace-Id"))
            {
                var traceId = request.Headers.GetValues("X-Trace-Id").FirstOrDefault();
                _logger.LogDebug("Service request with TraceId: {TraceId}", traceId);
            }

            _logger.LogDebug("Sending authenticated service request to {Uri}", request.RequestUri);
            
            return await base.SendAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding service authentication to request");
            throw;
        }
    }
}

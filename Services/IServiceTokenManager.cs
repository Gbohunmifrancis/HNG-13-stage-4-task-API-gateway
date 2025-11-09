namespace NotificationGateway.Services;

public interface IServiceTokenManager
{
    Task<string> GetServiceTokenAsync();
    Task RefreshTokenAsync();
}

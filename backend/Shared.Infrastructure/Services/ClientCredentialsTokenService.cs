using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using Shared.Infrastructure.Dtos;

namespace Shared.Infrastructure.Services;

internal sealed class ClientCredentialsTokenService : IDisposable
{
    private sealed record TokenData(AuthenticationHeaderValue Authorization, DateTime ExpiresAt);

    private TokenData? _cachedToken;
    private readonly HttpClient _httpClient;
    private readonly FormUrlEncodedContent _tokenRequestContent;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public ClientCredentialsTokenService(
        string issuer,
        string clientId,
        string clientSecret,
        HttpMessageHandler? tokenHttpMessageHandler = null)
    {
        _httpClient = tokenHttpMessageHandler is null
            ? new HttpClient()
            : new HttpClient(tokenHttpMessageHandler);
        _httpClient.BaseAddress = new Uri($"{issuer}/protocol/openid-connect/");
        _tokenRequestContent = new FormUrlEncodedContent([
            new("grant_type", "client_credentials"),
            new("client_id", clientId),
            new("client_secret", clientSecret)
        ]);
    }

    public async ValueTask<AuthenticationHeaderValue> GetAuthorizationAsync(CancellationToken cancellationToken)
    {
        if (TryGetValidAuthorization(out var authorization)) return authorization;

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            if (TryGetValidAuthorization(out authorization)) return authorization;

            var tokenResponse = await RequestNewTokenAsync(cancellationToken);
            authorization = new AuthenticationHeaderValue("Bearer", tokenResponse.AccessToken);
            _cachedToken = new TokenData(
                authorization,
                DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresIn));

            return authorization;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public void InvalidateAuthorization(AuthenticationHeaderValue authorization)
    {
        var cachedToken = _cachedToken;
        if (cachedToken?.Authorization.Equals(authorization) == true)
        {
            Interlocked.CompareExchange(ref _cachedToken, null, cachedToken);
        }
    }

    private bool TryGetValidAuthorization([NotNullWhen(true)] out AuthenticationHeaderValue? authorization)
    {
        var data = _cachedToken;
        if (data is not null && DateTime.UtcNow.AddSeconds(30) < data.ExpiresAt)
        {
            authorization = data.Authorization;
            return true;
        }

        authorization = null;
        return false;
    }

    private async Task<TokenResponse> RequestNewTokenAsync(CancellationToken cancellationToken)
    {
        // Content is allocated once and reused for every token refresh.
        using var response = await _httpClient.PostAsync("token", _tokenRequestContent, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
               ?? throw new InvalidOperationException("Keycloak returned an empty client-credentials response.");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _semaphore.Dispose();
        _tokenRequestContent.Dispose();
    }
}

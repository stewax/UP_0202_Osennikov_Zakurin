using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace TeacherHiring.Api.Services;

public sealed class GigaChatService
{
    private readonly IHttpClientFactory _factory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GigaChatService> _logger;
    private string? _accessToken;
    private DateTime _tokenExpiresAt;

    public GigaChatService(IHttpClientFactory factory, IConfiguration configuration, ILogger<GigaChatService> logger)
    {
        _factory = factory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken)
    {
        var key = _configuration["GigaChat:AuthorizationKey"];
        if (string.IsNullOrWhiteSpace(key))
            key = Environment.GetEnvironmentVariable("GIGACHAT_AUTHORIZATION_KEY");
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("GigaChat не настроен. Укажите GigaChat:AuthorizationKey в конфигурации сервера или переменную окружения GIGACHAT_AUTHORIZATION_KEY.");

        var token = await GetTokenAsync(key, cancellationToken);

        var client = _factory.CreateClient("gigachat-api");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        request.Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                model = _configuration["GigaChat:Model"] ?? "GigaChat",
                temperature = 0.3,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            }),
            Encoding.UTF8,
            "application/json");

        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("GigaChat completion failed: {Status}", (int)response.StatusCode);
            throw new HttpRequestException($"GigaChat вернул ошибку {(int)response.StatusCode}. Проверьте ключ и настройки интеграции.");
        }

        using var document = JsonDocument.Parse(body);
        return document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? "Модель не вернула текстовый ответ.";
    }

    private async Task<string> GetTokenAsync(string key, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_accessToken) && _tokenExpiresAt > DateTime.UtcNow.AddMinutes(1))
            return _accessToken;

        var client = _factory.CreateClient("gigachat-auth");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v2/oauth");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", key);
        request.Headers.Add("RqUID", Guid.NewGuid().ToString());

        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["scope"] = _configuration["GigaChat:Scope"] ?? "GIGACHAT_API_PERS"
        });

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("GigaChat OAuth failed: {Status}", (int)response.StatusCode);
            throw new HttpRequestException($"Не удалось авторизоваться в GigaChat (HTTP {(int)response.StatusCode}). Проверьте Authorization Key и доступ к API.");
        }

        using var document = JsonDocument.Parse(body);
        _accessToken = document.RootElement.GetProperty("access_token").GetString();

        var expires = document.RootElement.TryGetProperty("expires_at", out var exp) && exp.TryGetInt64(out var value)
            ? DateTimeOffset.FromUnixTimeMilliseconds(value).UtcDateTime
            : DateTime.UtcNow.AddMinutes(25);

        _tokenExpiresAt = expires;
        return _accessToken ?? throw new InvalidOperationException("GigaChat не вернул токен доступа.");
    }
}
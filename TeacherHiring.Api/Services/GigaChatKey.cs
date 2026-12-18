using System.Text.Json;

namespace TeacherHiring.Api.Services;

public static class GigaChatKey
{
    private const string FileName = "appsettings.Local.json";
    private sealed record LocalSettings(ChatSettings? GigaChat);
    private sealed record ChatSettings(string? AuthorizationKey);

    public static string? Read(IConfiguration config, string contentRoot)
    {
        // Read on each AI request so that changing the key needs no restart.
        var path = Path.Combine(contentRoot, FileName);
        if (!File.Exists(path))
        {
            // Both the API and the embedded server build to <project>/bin/<configuration>/<tfm>.
            var bin = new DirectoryInfo(contentRoot).Parent?.Parent;
            if (bin?.Name == "bin" && bin.Parent?.Parent is { } solution)
            {
                var api = Path.Combine(solution.FullName, "TeacherHiring.Api");
                if (File.Exists(Path.Combine(api, "TeacherHiring.Api.csproj")))
                    path = Path.Combine(api, FileName);
            }
        }

        if (File.Exists(path))
        {
            try
            {
                var settings = JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(path));
                var key = settings?.GigaChat?.AuthorizationKey?.Trim();
                if (!string.IsNullOrEmpty(key))
                    return key.Any(char.IsControl) ? null : key;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Do not disclose file contents or let a broken key file block sign-in.
                return null;
            }
        }

        var configured = config["GigaChat:AuthorizationKey"];
        return (string.IsNullOrWhiteSpace(configured) ? config["GIGACHAT_AUTHORIZATION_KEY"] : configured)?.Trim();
    }
}

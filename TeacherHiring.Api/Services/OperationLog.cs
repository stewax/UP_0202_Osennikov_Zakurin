using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TeacherHiring.Api.Services;

// Only typed diagnostics are recorded. Never serialize payloads, URLs or exception messages.
public sealed class OperationLog
{
    public static OperationLog Api { get; } = new("api");
    public static OperationLog Client { get; } = new("wpf");

    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private readonly string component;
    private readonly object gate = new();
    private DateOnly lastCleanup;

    private OperationLog(string component) => this.component = component;

    public void Write(string operation, string? route = null, string? method = null, int? status = null,
        long? elapsedMs = null, Exception? error = null, ulong? userId = null)
    {
        var timestamp = DateTimeOffset.UtcNow;
        var level = status >= 500 || error != null && status != 499 ? "Error" :
            status >= 400 ? "Warning" : "Information";
        try
        {
            var directory = Environment.GetEnvironmentVariable("TEACHER_HIRING_LOG_DIR");
            if (string.IsNullOrWhiteSpace(directory))
                directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TeacherHiring", "Logs");
            var entry = JsonSerializer.Serialize(new
            {
                timestamp, component, level, operation, method, route, status, elapsedMs, userId,
                traceId = Activity.Current?.TraceId.ToString(), errorType = error?.GetType().Name
            }, Json);
            lock (gate)
            {
                Directory.CreateDirectory(directory);
                var today = DateOnly.FromDateTime(timestamp.UtcDateTime);
                var file = FormattableString.Invariant($"teacherhiring-{component}-{today:yyyyMMdd}-{Environment.ProcessId}.jsonl");
                File.AppendAllText(Path.Combine(directory, file), entry + Environment.NewLine);
                if (lastCleanup == today) return;
                lastCleanup = today;
                foreach (var path in Directory.EnumerateFiles(directory, $"teacherhiring-{component}-????????-*.jsonl"))
                {
                    var parts = Path.GetFileNameWithoutExtension(path).Split('-');
                    if (parts.Length == 4 && parts[0] == "teacherhiring" && parts[1] == component && int.TryParse(parts[3], out _) &&
                        DateOnly.TryParseExact(parts[2], "yyyyMMdd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out var day) && day < today.AddDays(-13))
                        File.Delete(path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or System.Security.SecurityException)
        {
            Trace.TraceWarning("TeacherHiring log unavailable ({0})", ex.GetType().Name);
        }
    }
}

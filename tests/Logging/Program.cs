using System.Text.Json;
using TeacherHiring.Api.Services;

static void Check(bool passed, string description)
{
    if (!passed) throw new InvalidOperationException(description);
    Console.WriteLine($"OK {description}");
}

var folder = Directory.CreateTempSubdirectory("TeacherHiring-log-").FullName;
Environment.SetEnvironmentVariable("TEACHER_HIRING_LOG_DIR", folder);
var old = Path.Combine(folder, "teacherhiring-api-20000101-1.jsonl");
var unrelated = Path.Combine(folder, "other-20000101-1.jsonl");
File.WriteAllText(old, "");
File.WriteAllText(unrelated, "");

var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
await using var app = builder.Build();
app.Urls.Add("http://127.0.0.1:0");
app.UseMiddleware<RequestLoggingMiddleware>();
app.MapGet("/api/test/{id}", () => Results.Ok(new { value = "private-response" }));
app.MapPost("/api/auth", () => Results.Unauthorized());
app.MapGet("/api/error", (HttpContext _) => Task.FromException(new InvalidOperationException("private-error")));
await app.StartAsync();
try
{
    using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new(app.Urls.Single()) };
    http.DefaultRequestHeaders.Authorization = new("Bearer", "private-token");
    var requests = Enumerable.Range(0, 20).Select(_ => http.GetStringAsync("/api/test/private-id?search=private-search"));
    await Task.WhenAll(requests);
    using var rejected = await http.PostAsync("/api/auth", new StringContent("private-body"));
    using var error = await http.GetAsync("/api/error");
    Check((int)rejected.StatusCode == 401 && (int)error.StatusCode == 500, "HTTP status preserved");
}
finally
{
    await app.StopAsync();
}
Check(!File.Exists(old) && File.Exists(unrelated), "retention only affects old application logs");
var file = Directory.GetFiles(folder, "teacherhiring-api-*.jsonl").Single();
var lines = File.ReadAllLines(file);
Check(lines.Length == 22 && lines.All(line => !line.Contains("private-")), "no request or response secrets");
var rows = lines.Select(line => JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
Check(rows.Count(r => r.GetProperty("route").GetString() == "/api/test/{id}" &&
    r.GetProperty("status").GetInt32() == 200 && r.GetProperty("elapsedMs").GetInt64() >= 0 &&
    r.GetProperty("traceId").GetString()?.Length == 32) == 20, "concurrent requests and route template");
Check(rows.Any(r => r.GetProperty("level").GetString() == "Warning" && r.GetProperty("status").GetInt32() == 401), "unauthorized request");
Check(rows.Any(r => r.GetProperty("level").GetString() == "Error" &&
    r.GetProperty("errorType").GetString() == "InvalidOperationException"), "exception type");
Environment.SetEnvironmentVariable("TEACHER_HIRING_LOG_DIR", unrelated);
OperationLog.Api.Write("test");
Check(File.ReadAllText(unrelated) == "", "unavailable directory does not break logging caller");
File.Delete(unrelated);
File.Delete(file);
Directory.Delete(folder);

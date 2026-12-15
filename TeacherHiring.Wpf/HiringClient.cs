global using ApplicationInfo = TeacherHiring.Api.Controllers.ApplicationsController.ApplicationInfo;
global using ResumeInfo = TeacherHiring.Api.Controllers.ResumesController.ResumeInfo;
global using Session = TeacherHiring.Api.Controllers.AuthController.AuthResponse;
global using Staff = TeacherHiring.Api.Controllers.EmployeeIntegrationController.EmployeeInfo;
global using TeacherHiring.Api.Models;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using static TeacherHiring.Wpf.Controls;

using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TeacherHiring.Wpf;

public record Configuration(bool OrganizationConfigured, bool Ai);
public record QuizQuestion(string Question, string[] Options);
public record AssignedTest(string TestTitle, decimal? PassingScore, QuizQuestion[] Questions);
public record Attempt(ulong AttemptId, ulong ApplicationId, ulong TestId, string ResultStatus,
    decimal? Score, DateTime? CompletedAt, AssignedTest Test);
public record Credentials(string Login, string TemporaryPassword);
public record Analysis(string Result);
public record ImportedFile(string Text);

internal sealed class HiringClient(string url) : IDisposable
{
    private readonly HttpClient http = new()
    {
        BaseAddress = new Uri(url.TrimEnd('/') + "/api/"),
        Timeout = TimeSpan.FromSeconds(125)
    };

    public void SetSession(Session? session) =>
        http.DefaultRequestHeaders.Authorization = session == null ? null : new AuthenticationHeaderValue("Bearer", session.Token);

    public Task<T> Get<T>(string path) => Send<T>(HttpMethod.Get, path);
    public Task<T> Post<T>(string path, object body) => Send<T>(HttpMethod.Post, path, body);
    public Task Save(string path, object body, bool update = false) =>
        Send<object>(update ? HttpMethod.Put : HttpMethod.Post, path, body);

    public async Task<T> Send<T>(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        using var response = await http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            string? message = null;
            try
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (json.RootElement.TryGetProperty("message", out var value)) message = value.GetString();
            }
            catch (JsonException) { }
            if (response.StatusCode == HttpStatusCode.Unauthorized && !path.StartsWith("auth/"))
                throw new UnauthorizedAccessException("Сеанс завершён. Войдите в профиль снова.");
            throw new InvalidOperationException(message ?? $"Проверьте введённые данные. Код ошибки {(int)response.StatusCode}.");
        }
        if (typeof(T) == typeof(object)) return default!;
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    public void Dispose() => http.Dispose();
}

internal sealed record Workspace(Vacancy[] Vacancies, ApplicationInfo[] Applications, ResumeInfo[] Resumes,
    Attempt[] Attempts, Interview[] Interviews, Test[] Tests, Staff[] Employees)
{
    public static async Task<Workspace> Load(HiringClient api, bool organization)
    {
        var vacancies = api.Get<Vacancy[]>("vacancies");
        var applications = api.Get<ApplicationInfo[]>("applications");
        var resumes = api.Get<ResumeInfo[]>("resumes");
        var attempts = api.Get<Attempt[]>("testattempts");
        var meetings = api.Get<Interview[]>("interviews");
        var tests = organization ? api.Get<Test[]>("tests") : Task.FromResult<Test[]>([]);
        var employees = organization ? api.Get<Employee[]>("employees") : Task.FromResult<Employee[]>([]);
        await Task.WhenAll(vacancies, applications, resumes, attempts, meetings, tests, employees);
        return new Workspace(
            (await vacancies).OrderByDescending(v => v.CreatedAt).ToArray(),
            (await applications).OrderByDescending(a => a.AppliedAt).ToArray(),
            (await resumes).OrderByDescending(r => r.CreatedAt).ToArray(),
            await attempts, (await meetings).OrderBy(m => m.ScheduledAt).ToArray(), await tests,
            (await employees).Select(e => new Staff(e.EmployeeId, e.UserId,
                $"{e.User?.LastName} {e.User?.FirstName} {e.User?.MiddleName}".Trim(),
                e.PositionName, e.PersonnelNumber, e.EmploymentType, e.HireDate)).ToArray());
    }
}

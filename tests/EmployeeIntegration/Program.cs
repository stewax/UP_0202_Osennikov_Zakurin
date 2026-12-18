using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Controllers;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
    Console.WriteLine("OK " + message);
}

// Check the actual MySQL translation without opening a connection.
var mysqlOptions = new DbContextOptionsBuilder<TeacherHiringContext>()
    .UseMySql("Server=localhost;Database=test;", new MySqlServerVersion(new Version(8, 0, 36))).Options;
using (var mysql = new TeacherHiringContext(mysqlOptions))
{
    var sql = EmployeeDetails.From(mysql.Employees).ToQueryString();
    Check(!sql.Contains("password_hash", StringComparison.OrdinalIgnoreCase) &&
          sql.Split("CASE").Length == 4, "MySQL masks three possible login aliases without reading password hashes");
}

// Test data only. Do not start the production host or run its MySQL initialization.
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Error);
builder.Services.AddDataProtection().AddKeyManagementOptions(o => o.XmlRepository = new TestKeyRepository());
var options = new DbContextOptionsBuilder<TeacherHiringContext>().UseSqlite(connection).Options;
builder.Services.AddScoped<TeacherHiringContext>(_ => new TestContext(options));
builder.Services.AddControllers().AddApplicationPart(typeof(EmployeeIntegrationController).Assembly);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddAuthorization();
await using var app = builder.Build();
app.Urls.Add("http://127.0.0.1:0");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

using var scope = app.Services.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<TeacherHiringContext>();
await db.Database.EnsureCreatedAsync();
await app.StartAsync();
try
{
    using var http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new(app.Urls.Single()) };
    const string path = "/api/integration/employees/full";
    Check(await http.GetStringAsync(path) == "[]", "empty list without token");

    var role = new Role { RoleName = "Сотрудник" };
    db.Employees.AddRange(
        new Employee
        {
            User = new User { Role = role, Login = "private-number", PasswordHash = "private-hash",
                Email = "test@example.invalid", Phone = "100", LastName = "Астахов", FirstName = "Иван" },
            PositionName = "Teacher", PersonnelNumber = "private-number", Salary = 70000.50m,
            HireDate = new DateOnly(2020, 1, 1), Notes = "part time"
        },
        new Employee
        {
            User = new User { Role = role, Login = "private@example.invalid", PasswordHash = "private-hash2",
                Email = "PRIVATE@example.invalid", LastName = "Соколова", FirstName = "Анна", MiddleName = "Ивановна" },
            PersonnelNumber = "E-22", PositionName = "Manager", EmploymentStatus = "Уволен",
            HireDate = new DateOnly(2020, 1, 1), DismissalDate = new DateOnly(2021, 1, 1)
        });
    await db.SaveChangesAsync();

    using var response = await http.GetAsync(path);
    response.EnsureSuccessStatusCode();
    Check(response.Headers.CacheControl?.NoStore == true, "no-store");
    var json = await response.Content.ReadAsStringAsync();
    var rows = JsonSerializer.Deserialize<JsonElement[]>(json)!;
    Check(rows.Length == 2 && rows[1].GetProperty("employmentStatus").GetString() == "Уволен", "includes former staff");
    Check(rows[0].GetProperty("fullName").GetString() == "Астахов Иван" &&
          rows[0].GetProperty("salary").GetDecimal() == 70000.50m &&
          rows[0].GetProperty("email").GetString() == "test@example.invalid" &&
          rows[0].GetProperty("phone").GetString() == "100" &&
          rows[0].GetProperty("notes").GetString() == "part time" &&
          rows[1].GetProperty("personnelNumber").GetString() == "E-22", "employee details");
    Check(rows[0].GetProperty("personnelNumber").ValueKind == JsonValueKind.Null &&
          rows[1].GetProperty("email").ValueKind == JsonValueKind.Null &&
          !new[] { "private", "login", "password", "token", "\"user\"", "\"application\"" }
              .Any(key => json.Contains(key, StringComparison.OrdinalIgnoreCase)), "no credentials or nested entities");
    var former = db.Employees.Local.Single(e => e.DismissalDate != null).User!;
    former.Login = "+79000000000";
    former.Phone = " +79000000000 ";
    await db.SaveChangesAsync();
    var updated = await http.GetFromJsonAsync<JsonElement[]>(path);
    Check(updated![1].GetProperty("phone").ValueKind == JsonValueKind.Null, "phone used as login is hidden");

    var directory = await http.GetFromJsonAsync<JsonElement[]>("/api/employees");
    Check(directory!.Length == 2 && directory.All(r => r.EnumerateObject().Count() == 3), "existing public directory unchanged");
    var filtered = await http.GetFromJsonAsync<JsonElement[]>("/api/integration/employees/by-position?position=each");
    Check(filtered!.Length == 1 && filtered[0].EnumerateObject().Count() == 3, "existing position search unchanged");
    using var detail = await http.GetAsync("/api/employees/1");
    Check(detail.StatusCode == HttpStatusCode.Unauthorized, "organization-only endpoint remains protected");
}
finally
{
    await app.StopAsync();
}

sealed class TestKeyRepository : IXmlRepository
{
    private readonly List<XElement> keys = new();
    public IReadOnlyCollection<XElement> GetAllElements() => keys.ToArray();
    public void StoreElement(XElement element, string friendlyName) => keys.Add(element);
}

sealed class TestContext(DbContextOptions<TeacherHiringContext> options) : TeacherHiringContext(options)
{
    // SQLite can only sort signed integer columns. The production MySQL mapping remains unsigned.
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        base.ConfigureConventions(builder);
        builder.Properties<ulong>().HaveConversion<long>();
    }
}

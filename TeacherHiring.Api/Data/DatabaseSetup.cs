using Microsoft.EntityFrameworkCore;

namespace TeacherHiring.Api.Data;

public static class DatabaseSetup
{
    public static string LoadSettings(ConfigurationManager config)
    {
        var path = config["TEACHER_HIRING_SETTINGS"];
        if (!string.IsNullOrWhiteSpace(path))
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("Не найден файл, заданный в TEACHER_HIRING_SETTINGS. Проверьте путь или удалите эту переменную.");
            using var stream = File.OpenRead(path);
            var settings = new ConfigurationBuilder().AddJsonStream(stream).Build();
            var custom = settings.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrWhiteSpace(custom) &&
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")))
                config["ConnectionStrings:DefaultConnection"] = custom;
            if (string.IsNullOrWhiteSpace(config["GIGACHAT_AUTHORIZATION_KEY"]) &&
                string.IsNullOrWhiteSpace(config["GigaChat:AuthorizationKey"]))
                config["GigaChat:AuthorizationKey"] = settings["GigaChat:AuthorizationKey"];
        }

        var connection = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Проверьте appsettings.json из проекта TeacherHiring.Api или задайте ConnectionStrings__DefaultConnection.");
        return connection;
    }

    public static async Task Initialize(TeacherHiringContext db)
    {
        await db.Database.EnsureCreatedAsync();
        var roles = await db.Roles.Select(r => r.RoleName).ToListAsync();
        foreach (var role in new[] { "Кандидат", "Организация", "Сотрудник" }.Except(roles))
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO roles (role_name) VALUES ({role}) ON DUPLICATE KEY UPDATE role_name=role_name");
        }
    }
}

using Microsoft.EntityFrameworkCore;

namespace TeacherHiring.Api.Data;

public static class DatabaseSetup
{
    public static void LoadOriginalSettings(ConfigurationManager config)
    {
        var path = config["TEACHER_HIRING_SETTINGS"] ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "TeacherHiringSolution-master", "TeacherHiring.Api", "appsettings.json");
        if (!File.Exists(path)) return;
        using var stream = File.OpenRead(path);
        var original = new ConfigurationBuilder().AddJsonStream(stream).Build();
        if (string.IsNullOrWhiteSpace(config.GetConnectionString("DefaultConnection")))
            config["ConnectionStrings:DefaultConnection"] = original.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(config["GIGACHAT_AUTHORIZATION_KEY"]) &&
            string.IsNullOrWhiteSpace(config["GigaChat:AuthorizationKey"]))
            config["GigaChat:AuthorizationKey"] = original["GigaChat:AuthorizationKey"];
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

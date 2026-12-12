using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using BCrypt.Net;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Route("api/integration")]
public class IntegrationController : ControllerBase
{
    private readonly TeacherHiringContext _db;

    public IntegrationController(TeacherHiringContext db) => _db = db;

    public record EmployeeCredentials(string Login, string Password);

    public record EmployeeInfo(
        ulong UserId, ulong EmployeeId, string Login,
        string FullName, string Position);

    // Сервис передает учетные данные сотрудника по HTTPS.
    // Пароль/хеш пароля в ответ никогда не возвращается.
    [HttpPost("employee")]
    public async Task<IActionResult> GetEmployee(EmployeeCredentials request)
    {
        var user = await _db.Users
            .Include(u => u.Role)
            .Include(u => u.Employee)
            .SingleOrDefaultAsync(u => u.Login == request.Login);

        if (user == null ||
            user.Role?.RoleName != "Сотрудник" ||
            user.Employee == null ||
            !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Неверные учетные данные сотрудника." });

        if (user.MustChangePassword)
            return StatusCode(403, new { message = "Сначала смените временный пароль." });

        if (user.Employee.EmploymentStatus == "Уволен")
            return StatusCode(403, new { message = "Доступ сотрудника прекращен." });

        var fullName = string.Join(" ",
            new[] { user.LastName, user.FirstName, user.MiddleName }
                .Where(x => !string.IsNullOrWhiteSpace(x)));

        return Ok(new EmployeeInfo(
            user.UserId,
            user.Employee.EmployeeId,
            user.Login,
            fullName,
            user.Employee.PositionName));
    }
}

using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Route("api/applications")]
[Authorize(Roles = "Организация")]
public class HiringController : ControllerBase
{
    private readonly TeacherHiringContext _db;
    public HiringController(TeacherHiringContext db) => _db = db;

    public record HireRequest(string PersonnelNumber, string PositionName, string EmploymentType);

    [HttpPost("{id}/hire")]
    public async Task<IActionResult> Hire(ulong id, HireRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PersonnelNumber) || string.IsNullOrWhiteSpace(request.PositionName))
            return BadRequest(new { message = "Укажите табельный номер и должность." });

        var application = await _db.Applications.Include(a => a.Candidate)
            .FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (application?.Candidate == null) return NotFound(new { message = "Отклик или кандидат не найден." });
        if (application.Status == "Отказ") return Conflict(new { message = "Отклик отклонён." });
        if (request.PersonnelNumber.Trim().Length > 50 || request.PositionName.Trim().Length > 150)
            return BadRequest(new { message = "Проверьте длину номера и должности." });
        if (await _db.Users.AnyAsync(u => u.Login == request.PersonnelNumber.Trim()) ||
            await _db.Employees.AnyAsync(e => e.PersonnelNumber == request.PersonnelNumber.Trim()))
            return Conflict(new { message = "Такой табельный номер уже существует." });
        if (await _db.Employees.AnyAsync(e => e.UserId == application.CandidateId))
            return Conflict(new { message = "Кандидат уже оформлен как сотрудник." });

        var employeeRole = await _db.Roles.SingleOrDefaultAsync(r => r.RoleName == "Сотрудник");
        if (employeeRole == null) return BadRequest(new { message = "Добавьте роль «Сотрудник» в таблицу roles." });

        var temporaryPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(9)).Replace("/", "A").Replace("+", "B");
        var user = application.Candidate;
        user.Login = request.PersonnelNumber.Trim();
        user.RoleId = employeeRole.RoleId;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword);
        user.MustChangePassword = true;

        var employee = new Employee
        {
            UserId = user.UserId,
            ApplicationId = application.ApplicationId,
            PositionName = request.PositionName.Trim(),
            PersonnelNumber = request.PersonnelNumber.Trim(),
            EmploymentStatus = "Принят на работу",
            EmploymentType = string.IsNullOrWhiteSpace(request.EmploymentType) ? "Полная занятость" : request.EmploymentType,
            HireDate = DateOnly.FromDateTime(DateTime.Today),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        application.Status = "Принят на работу";
        await _db.CancelUpcomingInterviews(id);
        _db.Employees.Add(employee);
        await _db.SaveChangesAsync();

        return Ok(new { employeeId = employee.EmployeeId, login = user.Login, temporaryPassword });
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Route("api/integration/employees")]
[Authorize(Roles = "Организация")]
public class EmployeeIntegrationController(TeacherHiringContext db) : ControllerBase
{
    public record EmployeeInfo(ulong EmployeeId, ulong UserId, string FullName,
        string Position, string? PersonnelNumber, string EmploymentType, DateOnly HireDate);

    [HttpGet("full")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<List<EmployeeDetails>>> GetFullList(CancellationToken ct)
    {
        return await EmployeeDetails.From(db.Employees.AsNoTracking()).ToListAsync(ct);
    }

    [HttpGet("by-position")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<List<DirectoryEntry>>> ByPosition([FromQuery] string? position, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(position) || position.Trim().Length > 150)
            return BadRequest(new { message = "Укажите должность длиной до 150 символов." });

        var today = DateOnly.FromDateTime(DateTime.Today);
        var title = position.Trim();
        var search = title.ToUpperInvariant();
        var employees = db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus != "Уволен" && e.HireDate <= today &&
                (e.DismissalDate == null || e.DismissalDate > today) &&
                (e.ContractEndDate == null || e.ContractEndDate >= today) &&
                e.PositionName.ToUpper().Contains(search));

        // Сопоставление MySQL может считать разные буквы равными, например «е» и «ё».
        bool Matches(string value) => value.Contains(title, StringComparison.OrdinalIgnoreCase);
        if (!User.IsInRole("Организация"))
        {
            var entries = await DirectoryEntry.From(employees).ToListAsync(ct);
            return entries.Where(e => Matches(e.Position)).ToList();
        }

        var rows = await employees.OrderBy(e => e.User!.LastName).ThenBy(e => e.User!.FirstName).ThenBy(e => e.EmployeeId)
            .Select(e => new EmployeeInfo(e.EmployeeId, e.UserId,
                $"{e.User!.LastName} {e.User.FirstName} {e.User.MiddleName}".Trim(), e.PositionName,
                e.PersonnelNumber, e.EmploymentType, e.HireDate))
            .ToListAsync(ct);
        return Ok(rows.Where(e => Matches(e.Position)).ToList());
    }
}

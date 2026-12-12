using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Организация")]
    public class EmployeesController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public EmployeesController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<List<DirectoryEntry>>> GetEmployees(
            [FromQuery] string? employmentStatus, CancellationToken ct)
        {
            var query = _context.Employees.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(employmentStatus))
                query = query.Where(e => e.EmploymentStatus == employmentStatus);

            if (!User.IsInRole("Организация"))
                return await DirectoryEntry.From(query).ToListAsync(ct);

            return Ok(await query.Include(e => e.User).Include(e => e.Application).ToListAsync(ct));
        }

        [HttpGet("{id}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<Employee>> GetEmployee(ulong id, CancellationToken ct)
        {
            var employee = await _context.Employees.AsNoTracking()
                .Include(e => e.User)
                .Include(e => e.Application)
                .FirstOrDefaultAsync(e => e.EmployeeId == id, ct);

            if (employee == null) return NotFound(new { message = "Сотрудник не найден. Обновите список." });
            return employee;
        }

        [HttpPost]
        public async Task<ActionResult<Employee>> PostEmployee(Employee employee)
        {
            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetEmployee), new { id = employee.EmployeeId }, employee);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutEmployee(ulong id, Employee employee)
        {
            if (id != employee.EmployeeId) return BadRequest();
            employee.UpdatedAt = DateTime.UtcNow;
            _context.Entry(employee).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteEmployee(ulong id)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee == null) return NotFound();
            _context.Employees.Remove(employee);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

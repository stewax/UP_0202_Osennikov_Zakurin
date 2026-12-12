using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Кандидат,Организация,Сотрудник")]
    public class VacanciesController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public VacanciesController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Vacancy>>> GetVacancies([FromQuery] string? status, [FromQuery] string? subjectArea)
        {
            var query = _context.Vacancies.AsQueryable();
            if (!User.IsInRole("Организация")) query = query.Where(v => v.Status == "Опубликована");
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(v => v.Status == status);
            if (!string.IsNullOrWhiteSpace(subjectArea))
                query = query.Where(v => v.SubjectArea.Contains(subjectArea));
            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Vacancy>> GetVacancy(ulong id)
        {
            var vacancy = await _context.Vacancies.FindAsync(id);
            if (vacancy == null || (!User.IsInRole("Организация") && vacancy.Status != "Опубликована")) return NotFound();
            return vacancy;
        }

        [Authorize(Roles = "Организация")]
        [HttpPost]
        public async Task<ActionResult<Vacancy>> PostVacancy(Vacancy vacancy)
        {
            _context.Vacancies.Add(vacancy);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetVacancy), new { id = vacancy.VacancyId }, vacancy);
        }

        [Authorize(Roles = "Организация")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutVacancy(ulong id, Vacancy vacancy)
        {
            if (id != vacancy.VacancyId) return BadRequest();
            vacancy.UpdatedAt = DateTime.UtcNow;
            _context.Entry(vacancy).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "Организация")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteVacancy(ulong id)
        {
            var vacancy = await _context.Vacancies.FindAsync(id);
            if (vacancy == null) return NotFound();
            if (await _context.Applications.AnyAsync(a => a.VacancyId == id) || await _context.Tests.AnyAsync(t => t.VacancyId == id))
                return Conflict(new { message = "У вакансии есть отклики или тесты. Её можно закрыть." });
            _context.Vacancies.Remove(vacancy);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

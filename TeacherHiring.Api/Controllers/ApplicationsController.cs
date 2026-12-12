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
    public class ApplicationsController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public record CandidateInfo(ulong UserId, string FirstName, string LastName, string? MiddleName, string Email, string? Phone);
        public record VacancyInfo(ulong VacancyId, string Title, string SubjectArea, string Status);
        public record ApplicationInfo(ulong ApplicationId, ulong VacancyId, ulong CandidateId, ulong? ResumeId, string Status, string? CoverLetter, decimal? AiScore, DateTime? AppliedAt, CandidateInfo? Candidate, VacancyInfo? Vacancy);
        private static ApplicationInfo ToInfo(Application a) => new(a.ApplicationId, a.VacancyId, a.CandidateId, a.ResumeId, a.Status, a.CoverLetter, a.AiScore, a.AppliedAt,
            a.Candidate == null ? null : new CandidateInfo(a.Candidate.UserId, a.Candidate.FirstName, a.Candidate.LastName, a.Candidate.MiddleName, a.Candidate.Email, a.Candidate.Phone),
            a.Vacancy == null ? null : new VacancyInfo(a.Vacancy.VacancyId, a.Vacancy.Title, a.Vacancy.SubjectArea, a.Vacancy.Status));

        public ApplicationsController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ApplicationInfo>>> GetApplications(
            [FromQuery] ulong? vacancyId,
            [FromQuery] ulong? candidateId,
            [FromQuery] string? status)
        {
            if (!User.IsInRole("Организация")) candidateId = ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var query = _context.Applications
                .Include(a => a.Vacancy)
                .Include(a => a.Candidate)
                .Include(a => a.Resume)
                .AsQueryable();

            if (vacancyId.HasValue)
                query = query.Where(a => a.VacancyId == vacancyId.Value);
            if (candidateId.HasValue)
                query = query.Where(a => a.CandidateId == candidateId.Value);
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(a => a.Status == status);

            return (await query.ToListAsync()).Select(ToInfo).ToList();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ApplicationInfo>> GetApplication(ulong id)
        {
            var application = await _context.Applications
                .Include(a => a.Vacancy)
                .Include(a => a.Candidate)
                .Include(a => a.Resume)
                .FirstOrDefaultAsync(a => a.ApplicationId == id);

            if (application == null || (!User.IsInRole("Организация") && application.CandidateId.ToString() != User.FindFirstValue(ClaimTypes.NameIdentifier))) return NotFound();
            return ToInfo(application);
        }

        public record Apply(ulong VacancyId, ulong? ResumeId, string? CoverLetter);

        [Authorize(Roles = "Кандидат")]
        [HttpPost]
        public async Task<ActionResult<Application>> PostApplication(Apply input)
        {
            var candidateId = ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (!await _context.Vacancies.AnyAsync(v => v.VacancyId == input.VacancyId && v.Status == "Опубликована"))
                return BadRequest(new { message = "Вакансия закрыта." });
            if (!await _context.Resumes.AnyAsync(r => r.ResumeId == input.ResumeId && r.CandidateId == candidateId))
                return BadRequest(new { message = "Выберите своё резюме." });
            if (await _context.Applications.AnyAsync(a => a.VacancyId == input.VacancyId && a.CandidateId == candidateId))
                return Conflict(new { message = "Вы уже откликнулись на эту вакансию." });
            var application = new Application { CandidateId = candidateId, VacancyId = input.VacancyId,
                ResumeId = input.ResumeId, CoverLetter = input.CoverLetter };
            _context.Applications.Add(application);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetApplication), new { id = application.ApplicationId }, application);
        }

        [Authorize(Roles = "Организация")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutApplication(ulong id, Application application)
        {
            if (id != application.ApplicationId) return BadRequest();
            return await UpdateStatus(id, application.Status);
        }

        [Authorize(Roles = "Организация")]
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(ulong id, [FromBody] string status)
        {
            var application = await _context.Applications.FindAsync(id);
            if (application == null) return NotFound();
            if (status == "На рассмотрении") status = "Просмотрен";
            if (application.Status == "Принят на работу" || status is not ("Отправлен" or "Просмотрен" or "Отказ"))
                return Conflict(new { message = "Для смены этапа используйте соответствующее действие." });
            application.Status = status;
            if (status == "Отказ") await _context.CancelUpcomingInterviews(id);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "Организация")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteApplication(ulong id)
        {
            var application = await _context.Applications.FindAsync(id);
            if (application == null) return NotFound();
            _context.Applications.Remove(application);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

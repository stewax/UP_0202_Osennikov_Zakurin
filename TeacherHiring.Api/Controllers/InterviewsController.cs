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
    public class InterviewsController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public InterviewsController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Interview>>> GetInterviews(
            [FromQuery] ulong? applicationId,
            [FromQuery] ulong? organizerId,
            [FromQuery] string? status)
        {
            var query = _context.Interviews
                .Include(i => i.Application)
                .Include(i => i.Organizer)
                .AsQueryable();

            if (!User.IsInRole("Организация"))
            {
                var userId = ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
                query = query.Where(i => i.Application!.CandidateId == userId);
            }
            if (applicationId.HasValue)
                query = query.Where(i => i.ApplicationId == applicationId.Value);
            if (organizerId.HasValue)
                query = query.Where(i => i.OrganizerId == organizerId.Value);
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(i => i.Status == status);

            var items = await query.AsNoTracking().ToListAsync();
            if (!User.IsInRole("Организация"))
                foreach (var item in items)
                {
                    item.Organizer = null;
                    item.Feedback = null;
                }
            return items;
        }

        [Authorize(Roles = "Организация")]
        [HttpGet("{id}")]
        public async Task<ActionResult<Interview>> GetInterview(ulong id)
        {
            var interview = await _context.Interviews
                .Include(i => i.Application)
                .Include(i => i.Organizer)
                .FirstOrDefaultAsync(i => i.InterviewId == id);

            if (interview == null) return NotFound();
            return interview;
        }

        [Authorize(Roles = "Организация")]
        [HttpPost]
        public async Task<ActionResult<Interview>> PostInterview(Interview interview)
        {
            var app = await _context.Applications.FindAsync(interview.ApplicationId);
            if (app == null || app.Status is "Отказ" or "Принят на работу")
                return BadRequest(new { message = "Выберите активный отклик." });
            var time = interview.ScheduledAt.ToUniversalTime();
            if (time <= DateTime.UtcNow || string.IsNullOrWhiteSpace(interview.Location) && string.IsNullOrWhiteSpace(interview.MeetingUrl))
                return BadRequest(new { message = "Укажите будущее время и место встречи." });
            var organizer = ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (await _context.Interviews.AnyAsync(i => i.Status == "Запланировано" && i.ScheduledAt == time && i.OrganizerId == organizer))
                return Conflict(new { message = "На это время уже назначена встреча." });
            interview = new Interview { ScheduledAt = time, ApplicationId = app.ApplicationId,
                Location = interview.Location, MeetingUrl = interview.MeetingUrl, OrganizerId = organizer };
            app.Status = "Собеседование";
            _context.Interviews.Add(interview);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetInterview), new { id = interview.InterviewId }, interview);
        }

        [Authorize(Roles = "Организация")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutInterview(ulong id, Interview interview)
        {
            if (id != interview.InterviewId) return BadRequest();
            if (interview.Status is not ("Запланировано" or "Проведено" or "Отменено"))
                return BadRequest(new { message = "Неизвестный статус собеседования." });
            var current = await _context.Interviews.Include(i => i.Application)
                .FirstOrDefaultAsync(i => i.InterviewId == id);
            if (current == null) return NotFound();
            if (current.Status != "Запланировано") return Conflict();
            current.Status = interview.Status;
            current.Feedback = interview.Feedback;
            if (current.Status != "Запланировано" && current.Application?.Status == "Собеседование" &&
                !await _context.Interviews.AnyAsync(i => i.ApplicationId == current.ApplicationId &&
                    i.InterviewId != id && i.Status == "Запланировано"))
                current.Application.Status = "Просмотрен";
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "Организация")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteInterview(ulong id)
        {
            var interview = await _context.Interviews.FindAsync(id);
            if (interview == null) return NotFound();
            _context.Interviews.Remove(interview);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

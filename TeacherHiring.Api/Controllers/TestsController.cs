using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Организация")]
    public class TestsController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public TestsController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Test>>> GetTests([FromQuery] ulong? vacancyId)
        {
            var query = _context.Tests
                .Include(t => t.Vacancy)
                .Include(t => t.Creator)
                .AsQueryable();

            if (vacancyId.HasValue)
                query = query.Where(t => t.VacancyId == vacancyId.Value);

            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Test>> GetTest(ulong id)
        {
            var test = await _context.Tests
                .Include(t => t.Vacancy)
                .Include(t => t.Creator)
                .FirstOrDefaultAsync(t => t.TestId == id);

            if (test == null) return NotFound();
            return test;
        }

        [HttpPost]
        public async Task<ActionResult<Test>> PostTest(Test test)
        {
            var questions = QuizItem.Parse(test.Questions);
            if (test.PassingScore is < 0 or > 100 || questions.Length == 0 ||
                questions.Any(q => q == null || string.IsNullOrWhiteSpace(q.Question) || q.Options == null ||
                    q.Options.Any(string.IsNullOrWhiteSpace) || q.Options.Distinct().Count() < 2 ||
                    !q.Options.Contains(q.CorrectAnswer)))
                return BadRequest(new { message = "Проверьте вопросы и правильные ответы." });
            test.Creator = null;
            test.Vacancy = null;
            test.CreatedBy = ulong.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
            _context.Tests.Add(test);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetTest), new { id = test.TestId }, test);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutTest(ulong id, Test test)
        {
            if (id != test.TestId) return BadRequest();
            _context.Entry(test).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTest(ulong id)
        {
            var test = await _context.Tests.FindAsync(id);
            if (test == null) return NotFound();
            if (await _context.TestAttempts.AnyAsync(a => a.TestId == id)) return Conflict();
            _context.Tests.Remove(test);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

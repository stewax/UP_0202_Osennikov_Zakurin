using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Организация")]
    public class ResumeAnalysesController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public ResumeAnalysesController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ResumeAnalysis>>> GetResumeAnalyses(
            [FromQuery] ulong? resumeId,
            [FromQuery] ulong? vacancyId)
        {
            var query = _context.ResumeAnalyses
                .Include(ra => ra.Resume)
                .Include(ra => ra.Vacancy)
                .AsQueryable();

            if (resumeId.HasValue)
                query = query.Where(ra => ra.ResumeId == resumeId.Value);
            if (vacancyId.HasValue)
                query = query.Where(ra => ra.VacancyId == vacancyId.Value);

            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ResumeAnalysis>> GetResumeAnalysis(ulong id)
        {
            var analysis = await _context.ResumeAnalyses
                .Include(ra => ra.Resume)
                .Include(ra => ra.Vacancy)
                .FirstOrDefaultAsync(ra => ra.AnalysisId == id);

            if (analysis == null) return NotFound();
            return analysis;
        }

        [HttpPost]
        public async Task<ActionResult<ResumeAnalysis>> PostResumeAnalysis(ResumeAnalysis analysis)
        {
            _context.ResumeAnalyses.Add(analysis);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetResumeAnalysis), new { id = analysis.AnalysisId }, analysis);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutResumeAnalysis(ulong id, ResumeAnalysis analysis)
        {
            if (id != analysis.AnalysisId) return BadRequest();
            _context.Entry(analysis).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteResumeAnalysis(ulong id)
        {
            var analysis = await _context.ResumeAnalyses.FindAsync(id);
            if (analysis == null) return NotFound();
            _context.ResumeAnalyses.Remove(analysis);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

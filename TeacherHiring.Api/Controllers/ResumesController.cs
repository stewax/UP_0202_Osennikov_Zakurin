using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = "Кандидат,Организация,Сотрудник")]
public class ResumesController : ControllerBase
{
    private readonly TeacherHiringContext _context;
    public ResumesController(TeacherHiringContext context) => _context = context;

    public record CandidateInfo(ulong UserId, string FirstName, string LastName, string? MiddleName, string Email, string? Phone);
    public record ResumeInfo(ulong ResumeId, ulong CandidateId, string? ResumeTitle, string? FilePath, string? ExtractedText, string? Education, string? WorkExperience, string? Skills, DateTime? CreatedAt, CandidateInfo? Candidate);

    private static ResumeInfo ToInfo(Resume r) => new(r.ResumeId, r.CandidateId, r.ResumeTitle, r.FilePath, r.ExtractedText, r.Education, r.WorkExperience, r.Skills, r.CreatedAt,
        r.Candidate == null ? null : new CandidateInfo(r.Candidate.UserId, r.Candidate.FirstName, r.Candidate.LastName, r.Candidate.MiddleName, r.Candidate.Email, r.Candidate.Phone));

    private ulong CurrentUser => ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ResumeInfo>>> GetResumes([FromQuery] ulong? candidateId)
    {
        if (!User.IsInRole("Организация")) candidateId = CurrentUser;
        var query = _context.Resumes.Include(r => r.Candidate).AsQueryable();
        if (candidateId.HasValue) query = query.Where(r => r.CandidateId == candidateId.Value);
        return (await query.ToListAsync()).Select(ToInfo).ToList();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ResumeInfo>> GetResume(ulong id)
    {
        var resume = await _context.Resumes.Include(r => r.Candidate).FirstOrDefaultAsync(r => r.ResumeId == id);
        if (resume == null || (!User.IsInRole("Организация") && resume.CandidateId != CurrentUser)) return NotFound();
        return ToInfo(resume);
    }

    [Authorize(Roles = "Кандидат")]
    [HttpPost]
    public async Task<ActionResult<Resume>> PostResume(Resume resume)
    {
        resume.ResumeId = 0;
        resume.CandidateId = CurrentUser;
        resume.Candidate = null;
        resume.CreatedAt = DateTime.UtcNow;
        resume.FilePath = null;
        _context.Resumes.Add(resume);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetResume), new { id = resume.ResumeId }, resume);
    }

    [Authorize(Roles = "Кандидат")]
    [HttpPut("{id}")]
    public async Task<IActionResult> PutResume(ulong id, Resume resume)
    {
        if (id != resume.ResumeId) return BadRequest();
        var existing = await _context.Resumes.FindAsync(id);
        if (existing?.CandidateId != CurrentUser) return NotFound();
        existing.ResumeTitle = resume.ResumeTitle;
        existing.ExtractedText = resume.ExtractedText;
        existing.Education = resume.Education;
        existing.WorkExperience = resume.WorkExperience;
        existing.Skills = resume.Skills;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [Authorize(Roles = "Кандидат")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteResume(ulong id)
    {
        var resume = await _context.Resumes.FindAsync(id);
        if (resume == null || (!User.IsInRole("Организация") && resume.CandidateId != CurrentUser)) return NotFound();
        if (await _context.Applications.AnyAsync(a => a.ResumeId == id))
            return Conflict(new { message = "Резюме прикреплено к отклику." });
        _context.Resumes.Remove(resume);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}

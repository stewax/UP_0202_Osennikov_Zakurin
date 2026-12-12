using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers;

public record QuizItem(string Question, string[] Options, string CorrectAnswer)
{
    public static QuizItem[] Parse(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<QuizItem[]>(json ?? "[]", new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        }
        catch (JsonException) { return []; }
    }
}

[ApiController]
[Authorize(Roles = "Организация,Кандидат,Сотрудник")]
[Route("api/[controller]")]
public class TestAttemptsController(TeacherHiringContext db) : ControllerBase
{
    private ulong UserId => ulong.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private IQueryable<TestAttempt> Visible()
    {
        var query = db.TestAttempts.Include(a => a.Test).AsQueryable();
        if (!User.IsInRole("Организация"))
            query = query.Where(a => a.Application!.CandidateId == UserId);
        return query;
    }

    private static object Details(TestAttempt attempt)
    {
        var test = attempt.Test!;
        var questions = QuizItem.Parse(test.Questions).Select(q => new { q.Question, q.Options });
        return new
        {
            attempt.AttemptId, attempt.TestId, attempt.ApplicationId, attempt.ResultStatus,
            attempt.Score, attempt.StartedAt, attempt.CompletedAt,
            test = new { test.TestTitle, test.PassingScore, questions }
        };
    }

    [HttpGet]
    public async Task<IActionResult> List(ulong? testId, ulong? applicationId)
    {
        var query = Visible();
        if (testId.HasValue) query = query.Where(a => a.TestId == testId);
        if (applicationId.HasValue) query = query.Where(a => a.ApplicationId == applicationId);
        return Ok((await query.ToListAsync()).Select(Details));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(ulong id)
    {
        var attempt = await Visible().SingleOrDefaultAsync(a => a.AttemptId == id);
        return attempt == null ? NotFound() : Ok(Details(attempt));
    }

    public record Assignment(ulong ApplicationId, ulong TestId);

    [HttpPost]
    [Authorize(Roles = "Организация")]
    public async Task<IActionResult> Assign(Assignment input)
    {
        var app = await db.Applications.FindAsync(input.ApplicationId);
        var test = await db.Tests.FindAsync(input.TestId);
        if (app == null || test == null) return NotFound();
        if (app.Status is "Отказ" or "Принят на работу" ||
            (test.VacancyId.HasValue && test.VacancyId != app.VacancyId))
            return BadRequest(new { message = "Этот тест нельзя назначить по выбранному отклику." });
        if (await db.TestAttempts.AnyAsync(a => a.ApplicationId == app.ApplicationId && a.TestId == test.TestId))
            return Conflict(new { message = "Тест уже назначен." });

        var attempt = new TestAttempt { Application = app, Test = test };
        db.TestAttempts.Add(attempt);
        app.Status = "Тестирование";
        await db.SaveChangesAsync();
        return Ok(Details(attempt));
    }

    public record Submission(string[] Answers);

    [HttpPut("{id}")]
    [Authorize(Roles = "Кандидат")]
    public async Task<IActionResult> Submit(ulong id, Submission input)
    {
        var attempt = await Visible().Include(a => a.Application).SingleOrDefaultAsync(a => a.AttemptId == id);
        if (attempt == null) return NotFound();
        if (attempt.CompletedAt != null || attempt.Application!.Status is "Отказ" or "Принят на работу")
            return Conflict(new { message = "Попытка закрыта." });
        var questions = QuizItem.Parse(attempt.Test!.Questions);
        if (questions.Length == 0 || input.Answers.Length != questions.Length ||
            questions.Where((q, i) => !q.Options.Contains(input.Answers[i])).Any())
            return BadRequest(new { message = "Ответьте на все вопросы." });

        var correct = questions.Where((q, i) => q.CorrectAnswer == input.Answers[i]).Count();
        attempt.Score = Math.Round(100m * correct / questions.Length, 2);
        attempt.Answers = JsonSerializer.Serialize(input.Answers);
        attempt.CompletedAt = DateTime.UtcNow;
        attempt.ResultStatus = attempt.Score >= (attempt.Test.PassingScore ?? 60) ? "Пройден" : "Не пройден";
        await db.SaveChangesAsync();
        return Ok(Details(attempt));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Организация")]
    public async Task<IActionResult> Delete(ulong id)
    {
        var attempt = await db.TestAttempts.FindAsync(id);
        if (attempt == null) return NotFound();
        db.TestAttempts.Remove(attempt);
        await db.SaveChangesAsync();
        return NoContent();
    }
}

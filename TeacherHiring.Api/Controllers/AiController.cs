using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using TeacherHiring.Api.Services;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Authorize(Roles = "Организация")]
[Route("api/ai")]
public sealed class AiController : ControllerBase
{
    private readonly GigaChatService _gigachat;
    public AiController(GigaChatService gigachat) => _gigachat = gigachat;

    public sealed record AiRequest(string? Content, string? VacancyContext, string? CandidateData, string? Requirements);
    public sealed record AiResponse(string Result);

    [HttpPost("resume-analysis")]
    public Task<ActionResult<AiResponse>> AnalyzeResume([FromBody] AiRequest request, CancellationToken ct) =>
        Run("Ты эксперт по подбору преподавателей. Проанализируй резюме объективно и структурированно. Выдели сильные стороны, релевантный опыт, навыки, пробелы, вопросы для интервью и рекомендации. Не выдумывай факты; отмечай отсутствие данных. Не делай выводов о защищённых характеристиках человека.",
            request.Content, ct);

    [HttpPost("candidate-analysis")]
    public Task<ActionResult<AiResponse>> AnalyzeCandidates([FromBody] AiRequest request, CancellationToken ct) =>
        Run("Ты эксперт по подбору преподавателей. Сопоставь предоставленные профили кандидатов с вакансией. Для каждого оцени соответствие только по подтверждённым данным: релевантный опыт, образование, навыки, риски и вопросы для уточнения. Дай сравнительную таблицу и обоснованный итог. Не выдумывай факты и не используй защищённые характеристики для оценки.",
            $"ВАКАНСИЯ:\n{request.VacancyContext}\n\nКАНДИДАТЫ:\n{request.CandidateData ?? request.Content}", ct);

    [HttpPost("vacancy-generation")]
    public Task<ActionResult<AiResponse>> GenerateVacancy([FromBody] AiRequest request, CancellationToken ct) =>
        Run("Ты специалист по HR-маркетингу в сфере образования. Создай привлекательный, ясный и реалистичный текст вакансии на русском языке. Структура: название, о роли, обязанности, требования, условия, этапы отбора. Не добавляй неподтверждённые зарплаты, льготы или факты; неизвестное пометь как требующее заполнения.",
            request.Content, ct);

    private async Task<ActionResult<AiResponse>> Run(string system, string? input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input)) return BadRequest(new { message = "Заполните исходные данные для ИИ." });
        if (input.Length > 30000) return BadRequest(new { message = "Слишком большой текст. Максимум — 30 000 символов." });
        try { return Ok(new AiResponse(await _gigachat.CompleteAsync(system, input, ct))); }
        catch (InvalidOperationException ex) { return StatusCode(503, new { message = ex.Message }); }
        catch (HttpRequestException ex) when (ex.StatusCode == null && ex.InnerException != null)
        {
            return StatusCode(502, new { message = "Ошибка соединения с GigaChat. Проверьте сеть и сертификаты сервера." });
        }
        catch (HttpRequestException ex) { return StatusCode(502, new { message = ex.Message }); }
        catch (OperationCanceledException) { return StatusCode(408, new { message = "Время ожидания ответа GigaChat истекло." }); }
    }
}

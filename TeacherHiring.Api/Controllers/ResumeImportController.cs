using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Authorize(Roles = "Кандидат")]
[Route("api/resumes/import")]
public class ResumeImportController : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(6_000_000)]
    public IActionResult ReadDocx(IFormFile file)
    {
        try
        {
            using var archive = new ZipArchive(file.OpenReadStream());
            var entry = archive.GetEntry("word/document.xml");
            if (entry == null || entry.Length > 10_000_000) return BadRequest();
            using var document = entry.Open();
            using var reader = XmlReader.Create(document, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 10_000_000
            });
            XNamespace word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var paragraphs = XDocument.Load(reader).Descendants(word + "p")
                .Select(p => string.Concat(p.Descendants(word + "t").Select(t => t.Value)));
            return Ok(new { text = string.Join("\n", paragraphs) });
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException)
        {
            return BadRequest(new { message = "Не удалось прочитать DOCX. Проверьте файл." });
        }
    }
}

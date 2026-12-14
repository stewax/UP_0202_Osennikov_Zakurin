using System.IO;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Win32;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private static readonly string[] EmploymentTypes =
        ["Полная занятость", "Частичная занятость", "Временная занятость", "По договору"];

    private void VacancyEditor(Window owner, Vacancy? existing = null, string? draft = null)
    {
        var editor = new Editor(owner, existing == null ? "Создать вакансию" : "Изменить вакансию");
        var title = Field(editor.Body, "Должность", existing?.Title);
        title.MaxLength = 150;
        var subject = Field(editor.Body, "Предмет", existing?.SubjectArea);
        var type = Select(editor.Body, "Занятость", EmploymentTypes, existing?.EmploymentType);
        var salary = Field(editor.Body, "Зарплата от, ₽", existing?.SalaryFrom?.ToString("0.##"));
        var requirements = Field(editor.Body, "Требования", existing?.Requirements, 3);
        var description = Field(editor.Body, "Описание", draft ?? existing?.Description, 5);
        editor.Body.Children.Add(Space(ActionButton("Составить описание с GigaChat", async () =>
        {
            var prompt = $"{Required(title)}, {subject.Text}. {type.Text}. Зарплата от {salary.Text}. " +
                $"Требования — {requirements.Text}. Вводные — {description.Text}";
            var response = await Analyze("vacancy-generation", new { content = prompt });
            description.Text = response;
        }, "Sparkles"), top: 8));
        var status = Select(editor.Body, "Статус", ["Опубликована", "Черновик", "Закрыта"], existing?.Status);
        editor.Submit("Сохранить", () =>
        {
            decimal? amount = null;
            if (!string.IsNullOrWhiteSpace(salary.Text))
            {
                if (!decimal.TryParse(salary.Text, out var value) || value < 0)
                    throw new InvalidOperationException("Проверьте сумму зарплаты.");
                amount = value;
            }
            var vacancy = new Vacancy
            {
                VacancyId = existing?.VacancyId ?? 0, Title = Required(title), SubjectArea = Required(subject),
                Description = Required(description), Requirements = requirements.Text, Status = status.Text,
                EmploymentType = type.Text, SalaryFrom = amount, CreatedAt = existing?.CreatedAt ?? DateTime.UtcNow
            };
            var path = existing == null ? "vacancies" : $"vacancies/{vacancy.VacancyId}";
            return Commit(editor, api.Save(path, vacancy, existing != null), "Вакансия сохранена");
        });
        editor.ShowDialog();
    }

    private void VacancyDetails(Vacancy v)
    {
        var editor = new Editor(this, v.Title);
        var panel = editor.Body;
        panel.Children.Add(Badge(v.Status));
        Detail(panel, "Условия", Conditions(v));
        Detail(panel, "Описание", v.Description);
        Detail(panel, "Требования", v.Requirements);
        var related = data.Applications.Where(a => a.VacancyId == v.VacancyId).ToArray();
        if (Org)
        {
            var actions = Buttons(Command("Изменить", () => VacancyEditor(editor, v), "Pencil"),
                ActionButton(v.Status == "Опубликована" ? "Закрыть вакансию" : "Опубликовать", () =>
                {
                    var updated = new Vacancy
                    {
                        VacancyId = v.VacancyId, Title = v.Title, SubjectArea = v.SubjectArea,
                        Description = v.Description, Requirements = v.Requirements, CreatedAt = v.CreatedAt,
                        SalaryFrom = v.SalaryFrom, EmploymentType = v.EmploymentType,
                        Status = v.Status == "Опубликована" ? "Закрыта" : "Опубликована"
                    };
                    return Commit(editor, api.Save($"vacancies/{v.VacancyId}", updated, true), "Статус изменён");
                }));
            panel.Children.Add(actions);
            if (related.Length == 0)
                actions.Children.Add(Space(ActionButton("Удалить", async () =>
                {
                    if (MessageBox.Show(editor, "Удалить вакансию?", v.Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                        await Commit(editor, api.Send<object>(HttpMethod.Delete, $"vacancies/{v.VacancyId}"), "Вакансия удалена");
                }, "Trash2", plain: true), top: 8));
            else
            {
                panel.Children.Add(Space(Text("Отклики", 17, "Ink", true), top: 20));
                AddRows(panel, related.Select(a => ApplicationRow(a, editor)));
            }
        }
        else if (related.Length > 0)
            panel.Children.Add(Buttons(Command("Открыть отклик", () => ApplicationDetails(editor, related[0]), "Inbox")));
        else if (data.Resumes.Length == 0)
            panel.Children.Add(Buttons(Command("Создать резюме для отклика", () => ResumeEditor(editor), "Plus", true)));
        else
        {
            var resume = Select(panel, "Резюме", data.Resumes.Select(r => r.ResumeTitle ?? "Резюме"));
            var letter = Field(panel, "Сопроводительное письмо", lines: 4);
            editor.Submit("Откликнуться", () => Commit(editor, api.Save("applications", new
            {
                v.VacancyId, data.Resumes[resume.SelectedIndex].ResumeId, coverLetter = letter.Text
            }), "Отклик отправлен"));
        }
        editor.ShowDialog();
    }

    private async Task<string> ImportResume(string path)
    {
        if (new FileInfo(path).Length > 5_000_000) throw new InvalidOperationException("Файл должен быть до 5 МБ.");
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".txt": return await File.ReadAllTextAsync(path);
            case ".docx":
                using (var body = new MultipartFormDataContent())
                {
                    body.Add(new StreamContent(File.OpenRead(path)), "file", Path.GetFileName(path));
                    return (await api.Post<ImportedFile>("resumes/import", body)).Text;
                }
            case ".pdf":
                return await Task.Run(() =>
                {
                    using var pdf = UglyToad.PdfPig.PdfDocument.Open(path);
                    if (pdf.NumberOfPages > 50) throw new InvalidOperationException("Допустимо до 50 страниц.");
                    return string.Join(Environment.NewLine, pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
                });
            default: throw new InvalidOperationException("Используйте TXT, PDF или DOCX.");
        }
    }

    private void ResumeEditor(Window owner, ResumeInfo? resume = null)
    {
        var editor = new Editor(owner, "Резюме");
        var title = Field(editor.Body, "Название резюме", resume?.ResumeTitle);
        var content = Field(editor.Body, "Текст резюме", resume?.ExtractedText, 5);
        editor.Body.Children.Add(Space(ActionButton("Загрузить PDF, DOCX или TXT", async () =>
        {
            var picker = new OpenFileDialog { Filter = "Резюме (*.pdf, *.docx, *.txt)|*.pdf;*.docx;*.txt" };
            if (picker.ShowDialog(editor) != true) return;
            editor.Footer.IsEnabled = false;
            try
            {
                var text = await ImportResume(picker.FileName);
                if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Нет текстового слоя. Для скана требуется распознавание.");
                content.Text = text.Trim();
                if (string.IsNullOrWhiteSpace(title.Text)) title.Text = Path.GetFileNameWithoutExtension(picker.FileName);
            }
            finally { editor.Footer.IsEnabled = true; }
        }, "Upload"), top: 9));
        var education = Field(editor.Body, "Образование", resume?.Education, 2);
        var experience = Field(editor.Body, "Опыт работы", resume?.WorkExperience, 4);
        var skills = Field(editor.Body, "Навыки через запятую", resume == null ? "" : Skills(resume));
        editor.Submit("Сохранить резюме", () =>
        {
            if (new[] { content, education, experience, skills }.All(t => string.IsNullOrWhiteSpace(t.Text)))
                throw new InvalidOperationException("Заполните резюме или загрузите файл.");
            var saved = new Resume
            {
                ResumeId = resume?.ResumeId ?? 0, ResumeTitle = Required(title), ExtractedText = content.Text,
                Education = education.Text, WorkExperience = experience.Text,
                Skills = JsonSerializer.Serialize(skills.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            };
            return Commit(editor, api.Save(resume == null ? "resumes" : $"resumes/{resume.ResumeId}",
                saved, resume != null), "Резюме сохранено");
        });
        editor.ShowDialog();
    }

    private void ResumeDetails(Window owner, ResumeInfo resume)
    {
        var editor = new Editor(owner, NameOf(resume));
        AddResume(editor, resume);
        editor.ShowDialog();
    }

    private void AddResume(Editor editor, ResumeInfo resume)
    {
        Detail(editor.Body, "Резюме", resume.ResumeTitle);
        Detail(editor.Body, "Контакты", $"{resume.Candidate?.Email}   {resume.Candidate?.Phone}");
        Detail(editor.Body, "Образование", resume.Education);
        Detail(editor.Body, "Опыт работы", resume.WorkExperience);
        Detail(editor.Body, "Навыки", Skills(resume));
        Detail(editor.Body, "Текст резюме", resume.ExtractedText);
        var action = Org ? ActionButton("Анализ резюме в GigaChat", async () =>
        {
            var result = await Analyze("resume-analysis", new { content = Summary(resume) });
            if (editor.IsVisible) ShowText(editor, "Анализ резюме", result);
        }, "Sparkles") : Command("Редактировать", () => ResumeEditor(editor, resume), "Pencil");
        editor.Body.Children.Add(Buttons(action));
    }
}

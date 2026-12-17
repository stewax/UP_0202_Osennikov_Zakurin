namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private static string Summary(ResumeInfo? resume) => resume == null ? "Резюме не прикреплено" :
        string.Join(Environment.NewLine, new[] { resume.ResumeTitle, resume.Education,
            resume.WorkExperience, Skills(resume), resume.ExtractedText }.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static void ShowText(Window owner, string title, string content)
    {
        var dialog = new Editor(owner, title);
        var text = Field(dialog.Body, "Результат", content, 3);
        text.IsReadOnly = true;
        text.MaxLines = 25;
        dialog.ShowDialog();
    }

    private async Task<string> Analyze(string task, object input)
    {
        if (!config.Ai) throw new InvalidOperationException("Для работы с GigaChat задайте GIGACHAT_AUTHORIZATION_KEY при запуске сервера.");
        return (await api.Post<Analysis>("ai/" + task, input)).Result;
    }

    private UIElement Assistant()
    {
        var panel = Stack(Horizontal(Glyph("Sparkles", "#7546DC", 24), Space(Text("GigaChat", 21, "Ink", true), 10)));
        var mode = Select(panel, "Задача", ["Анализ резюме", "Сравнение кандидатов", "Создание вакансии"]);
        var source = Stack();
        panel.Children.Add(source);
        var output = Stack();
        panel.Children.Add(output);
        var vacancies = data.Vacancies.Where(v => data.Applications.Any(a => a.VacancyId == v.VacancyId)).ToArray();
        void ChangeMode()
        {
            source.Children.Clear();
            output.Children.Clear();
            Func<Task<string>> generate;
            if (mode.SelectedIndex == 0)
            {
                if (data.Resumes.Length == 0)
                {
                    Detail(source, "Резюме", "Пока нет резюме для анализа.");
                    return;
                }
                var choice = Select(source, "Резюме", data.Resumes.Select(r => $"{NameOf(r)} · {r.ResumeTitle}"));
                generate = () => Analyze("resume-analysis", new { content = Summary(data.Resumes[choice.SelectedIndex]) });
            }
            else if (mode.SelectedIndex == 1)
            {
                if (vacancies.Length == 0)
                {
                    Detail(source, "Кандидаты", "Нет вакансий с откликами.");
                    return;
                }
                var vacancy = Select(source, "Вакансия", vacancies.Select(v => v.Title));
                var people = Stack();
                source.Children.Add(people);
                void Candidates()
                {
                    people.Children.Clear();
                    var selected = vacancies[vacancy.SelectedIndex];
                    foreach (var a in data.Applications.Where(a => a.VacancyId == selected.VacancyId))
                        people.Children.Add(Space(new CheckBox
                        {
                            Content = $"{NameOf(a)} · {a.Status}", Tag = a, IsChecked = true
                        }, top: 10));
                }
                vacancy.SelectionChanged += (_, _) => Candidates();
                Candidates();
                generate = async () =>
                {
                    var v = vacancies[vacancy.SelectedIndex];
                    var selected = people.Children.OfType<CheckBox>().Where(c => c.IsChecked == true)
                        .Select(c => (ApplicationInfo)c.Tag).ToList();
                    if (selected.Count == 0) throw new InvalidOperationException("Выберите кандидатов.");
                    var profiles = selected.Select(a =>
                    {
                        var scores = data.Attempts.Where(t => t.ApplicationId == a.ApplicationId && t.CompletedAt != null)
                            .Select(t => $"{t.Test.TestTitle} — {t.Score}%");
                        return $"Отклик №{a.ApplicationId}\n{Summary(Attached(a))}\n{string.Join(", ", scores)}";
                    });
                    var result = await Analyze("candidate-analysis", new
                    {
                        vacancyContext = $"{v.Title}\n{v.Description}\n{v.Requirements}",
                        candidateData = string.Join("\n\n", profiles)
                    });
                    return string.Join("\n", selected.Select(a => $"Отклик №{a.ApplicationId} — {NameOf(a)}")) + "\n\n" + result;
                };
            }
            else
            {
                var prompt = Field(source, "Должность, требования и условия", lines: 5);
                generate = () => Analyze("vacancy-generation", new { content = Required(prompt) });
            }
            var run = ActionButton("Отправить в GigaChat", async () =>
            {
                mode.IsEnabled = source.IsEnabled = false;
                output.Children.Clear();
                output.Children.Add(Space(Text("GigaChat готовит ответ…", 14, "Muted"), top: 15));
                try
                {
                    var answer = await generate();
                    output.Children.Clear();
                    var result = Field(output, "Ответ GigaChat", answer, 8);
                    result.MaxLines = 22;
                    if (mode.SelectedIndex == 2)
                        output.Children.Add(Buttons(Command("Перенести в вакансию", () => VacancyEditor(this, draft: result.Text), "Plus")));
                }
                catch { output.Children.Clear(); throw; }
                finally { mode.IsEnabled = source.IsEnabled = true; }
            }, "Sparkles", true);
            source.Children.Add(Buttons(run));
        }
        mode.SelectionChanged += (_, _) => ChangeMode();
        ChangeMode();
        return Card(panel, 24);
    }
}

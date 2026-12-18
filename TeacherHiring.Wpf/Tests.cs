using System.Net.Http;
using System.Text.Json;
using TeacherHiring.Api.Controllers;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private void TestEditor(Window owner)
    {
        var editor = new Editor(owner, "Создать тест");
        var title = Field(editor.Body, "Название теста");
        var score = Field(editor.Body, "Проходной балл, %", "60");
        var questions = Stack();
        editor.Body.Children.Add(questions);
        var inputs = new List<(TextBox Prompt, TextBox Options, TextBox Correct)>();
        void AddQuestion()
        {
            var section = Stack();
            var prompt = Field(section, $"Вопрос {inputs.Count + 1}");
            var options = Field(section, "Варианты ответа, каждый с новой строки", lines: 3);
            var correct = Field(section, "Номер правильного ответа", "1");
            inputs.Add((prompt, options, correct));
            questions.Children.Add(Space(Card(section, 12, "Raised"), top: 14));
            Motion.Reveal(section);
            prompt.BringIntoView();
        }
        AddQuestion();
        editor.Body.Children.Add(Buttons(Command("Добавить вопрос", AddQuestion, "Plus")));
        editor.Submit("Сохранить тест", () =>
        {
            if (!decimal.TryParse(Required(score), out var passing) || passing is < 0 or > 100)
                throw new InvalidOperationException("Введите проходной балл от 0 до 100.");
            var items = new List<QuizItem>();
            foreach (var item in inputs)
            {
                var options = Required(item.Options).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (options.Length < 2 || options.Distinct().Count() != options.Length ||
                    !int.TryParse(Required(item.Correct), out var answer) || answer < 1 || answer > options.Length)
                    throw new InvalidOperationException("Проверьте варианты и номер правильного ответа.");
                items.Add(new QuizItem(Required(item.Prompt), options, options[answer - 1]));
            }
            return Commit(editor, api.Save("tests", new
            {
                testTitle = Required(title), passingScore = passing, questions = JsonSerializer.Serialize(items)
            }), "Тест создан");
        });
        editor.ShowDialog();
    }

    private void TestDetails(Test test)
    {
        var editor = new Editor(this, test.TestTitle);
        foreach (var item in QuizItem.Parse(test.Questions))
        {
            Detail(editor.Body, item.Question, string.Join(Environment.NewLine, item.Options));
            editor.Body.Children.Add(Space(Text("Правильный ответ — " + item.CorrectAnswer, 13, "Mint"), top: 6));
        }
        editor.ShowDialog();
    }

    private void AssignTest(Window owner, ApplicationInfo app)
    {
        var available = data.Tests.Where(t => (t.VacancyId == null || t.VacancyId == app.VacancyId)
            && !data.Attempts.Any(a => a.TestId == t.TestId && a.ApplicationId == app.ApplicationId)).ToArray();
        var editor = new Editor(owner, "Назначить тест");
        Detail(editor.Body, "Отклик", Caption(app));
        if (available.Length == 0)
        {
            Detail(editor.Body, "Тесты", "Нет доступных тестов для этого отклика.");
            editor.Body.Children.Add(Buttons(Command("Создать тест", () => TestEditor(editor), "Plus")));
        }
        else
        {
            var test = Select(editor.Body, "Тест", available.Select(t => t.TestTitle));
            editor.Submit("Назначить", () => Commit(editor, api.Save("testattempts", new
            {
                app.ApplicationId, available[test.SelectedIndex].TestId
            }), "Тест назначен"));
        }
        editor.ShowDialog();
    }

    private void RunTest(Window owner, Attempt attempt)
    {
        var editor = new Editor(owner, attempt.Test.TestTitle);
        if (attempt.CompletedAt != null || !Candidate || ClosedApplication(FindApp(attempt.ApplicationId)))
        {
            Detail(editor.Body, "Результат", attempt.CompletedAt != null
                ? $"{attempt.ResultStatus} · {attempt.Score:0.##}%" : Org ? attempt.ResultStatus : "Попытка закрыта");
            editor.ShowDialog();
            return;
        }
        var groups = new List<RadioButton[]>();
        foreach (var question in attempt.Test.Questions)
        {
            editor.Body.Children.Add(Space(Text($"{groups.Count + 1}. {question.Question}", 15, "Ink", true), top: 16, bottom: 8));
            var buttons = question.Options.Select(option => new RadioButton
            {
                GroupName = "question" + groups.Count, Content = Text(option), Tag = option,
                Margin = new Thickness(5, 6, 0, 6), VerticalContentAlignment = VerticalAlignment.Center
            }).ToArray();
            groups.Add(buttons);
            foreach (var button in buttons) editor.Body.Children.Add(button);
        }
        editor.Submit("Завершить тест", async () =>
        {
            var answers = groups.Select(g => g.FirstOrDefault(b => b.IsChecked == true)?.Tag as string).ToArray();
            if (answers.Any(string.IsNullOrEmpty)) throw new InvalidOperationException("Ответьте на все вопросы.");
            var result = await api.Send<Attempt>(HttpMethod.Put, $"testattempts/{attempt.AttemptId}", new { answers });
            await Commit(editor, Task.CompletedTask, $"{result.ResultStatus} · {result.Score:0.##}%");
        });
        editor.ShowDialog();
    }
}

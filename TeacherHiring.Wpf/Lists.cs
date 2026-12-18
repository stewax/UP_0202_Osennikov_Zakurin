using System.Text.Json;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private static DateTime Local(DateTime date) => DateTime.SpecifyKind(date, DateTimeKind.Utc).ToLocalTime();
    private ApplicationInfo FindApp(ulong id) => data.Applications.First(a => a.ApplicationId == id);
    private ResumeInfo? Attached(ApplicationInfo a) => data.Resumes.FirstOrDefault(r => r.ResumeId == a.ResumeId);
    private static string NameOf(ApplicationInfo a) => $"{a.Candidate?.FirstName} {a.Candidate?.LastName}";
    private static string NameOf(ResumeInfo r) => $"{r.Candidate?.FirstName} {r.Candidate?.LastName}";
    private static string Caption(ApplicationInfo a) => $"{NameOf(a)} · {a.Vacancy?.Title}";
    private static bool ClosedApplication(ApplicationInfo a) => a.Status is "Отказ" or "Принят на работу";
    private static string Skills(ResumeInfo r)
    {
        if (string.IsNullOrWhiteSpace(r.Skills)) return "";
        try { return string.Join(", ", JsonSerializer.Deserialize<string[]>(r.Skills) ?? []); }
        catch (JsonException) { return r.Skills; }
    }

    private Button ApplicationRow(ApplicationInfo app, Window owner)
    {
        var title = Org ? NameOf(app) : app.Vacancy?.Title ?? "";
        var subtitle = Org ? app.Vacancy?.Title : app.AppliedAt?.ToString("dd.MM.yyyy");
        var identity = Columns((44, Space(Avatar(title, app.CandidateId + 4), right: 8)),
            (-1, Space(Text(title, 15, "Ink", true), right: 7)));
        return Row(title, Columns((-1, identity), (-1, Space(Text(subtitle, 15, "Ink"), right: 9)),
            (141, Badge(app.Status)), (16, Glyph("ChevronRight", "Muted", 14))), () => ApplicationDetails(owner, app));
    }

    private static string Conditions(Vacancy v) =>
        $"{v.EmploymentType} · " + (v.SalaryFrom.HasValue ? $"от {v.SalaryFrom:N0} ₽" : "По договорённости");

    private Button VacancyRow(Vacancy v)
    {
        var glyph = v.Title.ToLowerInvariant() switch
        {
            var s when s.Contains("математ") => "Calculator",
            var s when s.Contains("информат") => "CodeXml",
            var s when s.Contains("язык") => "Languages",
            var s when s.Contains("физик") => "Atom",
            _ => "BookOpen"
        };
        UIElement info = Org ? Badge(v.Status)
            : data.Applications.Any(a => a.VacancyId == v.VacancyId)
                ? Badge("Отклик отправлен")
                : Text("Подробнее", 13, "Mint", true);
        var compact = page == "Обзор";
        FrameworkElement title = compact ? Text(v.Title, 15, "Ink", true) : Pair(v.Title, Conditions(v));
        var row = Columns((50, Space(Tile(Glyph(glyph, "Mint"), "Raised", 38, true), right: 12)),
            (-1, Space(title, right: 10)), (0, info),
            (0, compact ? new Border() : Space(Glyph("ChevronRight", "Muted", 14), 10)));
        return Row(v.Title, row, () => VacancyDetails(v));
    }

    private Button MeetingRow(Interview meeting, Window owner, bool compact = false)
    {
        var a = FindApp(meeting.ApplicationId);
        var date = Local(meeting.ScheduledAt);
        var person = Pair(Org ? NameOf(a) : a.Vacancy?.Title, Org ? a.Vacancy?.Title : meeting.Location ?? "Онлайн");
        var accent = new Border
        {
            BorderBrush = Paint("Line"), BorderThickness = new Thickness(1, 0, 0, 0),
            Padding = new Thickness(10, 0, 0, 0), Child = person
        };
        var remote = !string.IsNullOrWhiteSpace(meeting.MeetingUrl) || meeting.Location == "Онлайн";
        var icon = Glyph(remote ? "Video" : "MapPin", "Mint", 17);
        var body = compact
            ? Columns((48, Space(Tile(icon, "Raised", 34, true), right: 14)),
                (65, Text(date.ToString("HH:mm"), 16, "Ink", true)), (-1, accent))
            : Columns((135, Text(date.ToString("dd.MM.yyyy  HH:mm"), 14, "Ink", true)),
                (-1, accent), (0, Badge(meeting.Status)), (30, Space(icon, left: 10)));
        return Row(Caption(a), body, () => MeetingEditor(owner, meeting));
    }

    private Button AttemptRow(Attempt attempt, Window owner)
    {
        var app = FindApp(attempt.ApplicationId);
        var description = Org ? Caption(app) : app.Vacancy?.Title;
        var completed = attempt.CompletedAt != null;
        return Row(attempt.Test.TestTitle, Columns((34, Space(Glyph("ClipboardCheck", "Mint"), right: 12)),
            (-1, Pair(attempt.Test.TestTitle, description)), (0, Space(Text(completed ? $"{attempt.Score:0.##}%" : ""), right: 9)),
            (0, Badge(!completed && ClosedApplication(app) ? "Закрыта" : attempt.ResultStatus))), () =>
        {
            if (Org && owner == this) ApplicationDetails(this, app);
            else RunTest(owner, attempt);
        });
    }

    private UIElement ListPage()
    {
        var search = new TextBox { MinWidth = 160, VerticalContentAlignment = VerticalAlignment.Center };
        var filters = new ComboBox { MinWidth = 190 };
        var rows = Stack();
        var tests = Stack();
        string[] statuses = page switch
        {
            "Вакансии" => data.Vacancies.Select(v => v.Status).Distinct().ToArray(),
            "Отклики" => data.Applications.Select(a => a.Status).Distinct().ToArray(),
            "Собеседования" => data.Interviews.Select(m => m.Status).Distinct().ToArray(),
            _ => []
        };
        filters.ItemsSource = statuses.Prepend("Все статусы");
        filters.SelectedIndex = 0;
        if (statuses.Length < 2) filters.Visibility = Visibility.Collapsed;

        void Update()
        {
            rows.Children.Clear();
            tests.Children.Clear();
            bool Match(string value, string? status = null) =>
                (filters.SelectedIndex <= 0 || filters.SelectedItem?.ToString() == status) &&
                value.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase);
            IEnumerable<UIElement> items = page switch
            {
                "Вакансии" => data.Vacancies.Where(v => Match($"{v.Title} {v.SubjectArea} {v.Description}", v.Status)).Select(VacancyRow),
                "Отклики" => data.Applications.Where(a => Match($"{Caption(a)} {a.Status}", a.Status)).Select(a => ApplicationRow(a, this)),
                "Собеседования" => data.Interviews.Where(m => Match($"{Caption(FindApp(m.ApplicationId))} {m.Location}", m.Status))
                    .Select(m => MeetingRow(m, this)),
                "Резюме" => data.Resumes.Where(r => Match($"{NameOf(r)} {Summary(r)}")).Select(r =>
                    Row(r.ResumeTitle ?? "Резюме", Columns((48, Space(Avatar(NameOf(r), r.CandidateId), right: 12)),
                    (-1, Pair(r.ResumeTitle, $"{NameOf(r)} · {r.CreatedAt:dd.MM.yyyy}")), (0, Glyph("ChevronRight", "Muted", 14))),
                    () => ResumeDetails(this, r))),
                _ when Org => data.Tests.Where(t => Match(t.TestTitle)).Select(t =>
                    Row(t.TestTitle, Columns((40, Space(Glyph("ClipboardList", "Mint"), right: 15)),
                    (-1, Pair(t.TestTitle, $"Проходной балл · {t.PassingScore ?? 60:0.##}%")), (0, Glyph("ChevronRight", "Muted", 14))),
                    () => TestDetails(t))),
                _ => data.Attempts.Where(t => Match(t.Test.TestTitle)).Select(t => AttemptRow(t, this))
            };
            AddRows(rows, items, "Нет записей по заданным условиям");
            if (page == "Тесты" && Org)
                AddRows(tests, data.Attempts.Where(t => Match(t.Test.TestTitle + Caption(FindApp(t.ApplicationId))))
                    .Select(t => AttemptRow(t, this)), "Назначьте тест в карточке отклика");
        }
        search.TextChanged += (_, _) => Update();
        filters.SelectionChanged += (_, _) => Update();
        Update();
        var tools = Columns((0, Space(Horizontal(Glyph("Search"), Space(Text("Поиск", 14, "Muted"), 7)), right: 12)),
            (-1, search), (0, Space(filters, left: 12)));
        var content = Stack(Space(tools, bottom: 17), Card(rows, 0));
        if (page == "Тесты" && Org) content.Children.Add(Space(Section("Назначенные тесты", tests), top: 20));
        return content;
    }

    private UIElement DirectoryPage()
    {
        var rows = Stack();
        void ShowEmployees(IEnumerable<Staff> list)
        {
            rows.Children.Clear();
            AddRows(rows, list.Select(EmployeeRow), "Сотрудники не найдены");
        }
        ShowEmployees(data.Employees);
        const string all = "Все должности";
        var positions = new ComboBox
        {
            ItemsSource = data.Employees.Select(e => e.Position).Distinct(StringComparer.OrdinalIgnoreCase)
                .Order().Prepend(all),
            IsEditable = true, IsTextSearchEnabled = false, SelectedIndex = 0, Width = 340,
            ToolTip = "Введите часть должности или выберите из списка"
        };
        var tools = Horizontal(Space(Text("Должность", 14, "Muted"), right: 12), positions);
        async Task Search(string text)
        {
            var query = text.Trim();
            tools.IsEnabled = false;
            try
            {
                if (query.Length == 0 || query == all)
                {
                    ShowEmployees(data.Employees);
                    return;
                }
                var results = await api.Get<Staff[]>("integration/employees/by-position?position=" + Uri.EscapeDataString(query));
                ShowEmployees(results);
            }
            catch (Exception ex) { Notify(ex.Message); }
            finally { tools.IsEnabled = true; }
        }
        positions.SelectionChanged += async (_, _) =>
        {
            if (positions.SelectedItem is string selected) await Search(selected);
        };
        var find = ActionButton("Найти", () => Search(positions.Text), "Search");
        find.IsDefault = true;
        tools.Children.Add(Space(find, left: 10));
        return Stack(Space(tools, bottom: 18), Card(rows, 0));
    }
}

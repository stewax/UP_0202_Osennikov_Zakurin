using System.Windows.Controls.Primitives;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private static readonly string[] Tints = ["#EAF1FF", "#F1ECFF", "#FFF2DF", "#E3F7FA", "#FFEAF0", "#E0F8EF", "#EFF1F5"];
    private static readonly string[] Colors = ["#315FE3", "#7742D4", "#AD6209", "#077B8D", "#BD4062", "#09815E", "#687385"];
    private static readonly string[] Accents = ["#4476FF", "#9560F8", "#FF9D33", "#01B9CA", "#FF6281", "#13B681"];
    private static Border Divider() => new() { Height = 1, Background = Paint("#EDF0F6") };

    private static StackPanel Pair(string? title, string? subtitle) =>
        Stack(Text(title, 14, "Ink", true), Space(Text(subtitle, 12, "Muted"), top: 2));

    private static Border Avatar(string name, ulong seed)
    {
        var index = (int)(seed % 6);
        var initials = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s => s[0]));
        var label = Text(initials, 12, Colors[index], true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return Tile(label, Tints[index], 36, true);
    }

    private Border Badge(string status)
    {
        var index = status switch
        {
            "Отправлен" => 0, "Просмотрен" => 2, "Собеседование" => 1,
            "Тестирование" or "В процессе" => 3, "Отказ" or "Не пройден" => 4,
            "Закрыта" or "Черновик" or "Отменено" or "Уволен" => 6, _ => 5
        };
        return new Border
        {
            Child = Text(status == "Отправлен" && Org ? "Новый" : status, 12, Colors[index], true),
            Background = Paint(Tints[index]), CornerRadius = new CornerRadius(7),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(9, 5, 9, 5)
        };
    }

    private static void AddRows(StackPanel parent, IEnumerable<UIElement> rows, string empty = "Нет записей")
    {
        var count = 0;
        foreach (var row in rows)
        {
            if (count++ > 0) parent.Children.Add(Divider());
            parent.Children.Add(row);
        }
        if (count == 0) parent.Children.Add(Space(Text(empty, 14, "Muted"), 18, 24, 18, 24));
    }

    private static Button Row(string name, UIElement content, Action open) =>
        RowAsync(name, content, () => { open(); return Task.CompletedTask; });

    private static Button RowAsync(string name, UIElement content, Func<Task> open)
    {
        var button = Clickable(content, name, open);
        button.Padding = new Thickness(16, 13, 16, 13);
        button.MinHeight = 63;
        return button;
    }

    private static Border Section(string title, UIElement body, Button? link = null)
    {
        var header = Columns((-1, Text(title, 19, "Ink", true)), (0, (UIElement?)link ?? new Border()));
        return Card(Stack(Space(header, 19, 13, 14, 12), body), 0);
    }

    private Button Link(string name, string target)
    {
        var button = Clickable(Horizontal(Text(name, 13, "Blue", true), Space(Glyph("ArrowRight", "Blue", 15), 6)),
            name, () => Navigate(target));
        button.Padding = new Thickness(4, 8, 4, 8);
        return button;
    }

    private UIElement Overview()
    {
        var open = data.Vacancies.Where(v => v.Status == "Опубликована");
        var meetings = data.Interviews.Where(i => i.Status == "Запланировано").ToArray();

        var labels = Columns((-1, Text("Кандидат", 12, "Muted")), (-1, Text("Вакансия", 12, "Muted")),
            (142, Text("Статус", 12, "Muted")));
        var apps = Stack(new Border { Background = Paint("#F8F9FC"), Child = labels, Padding = new Thickness(16, 10, 16, 10) });
        AddRows(apps, data.Applications.Take(5).Select(a => ApplicationRow(a, this)));
        var vacancies = Stack();
        AddRows(vacancies, open.Take(4).Select(VacancyRow));
        var left = Stack(Section("Последние отклики", apps, Link("Все отклики", "Отклики")),
            Space(Section("Активные вакансии", vacancies, Link("Все вакансии", "Вакансии")), top: 18));
        var ai = Card(Stack(Horizontal(Glyph("Sparkles", "#7046DF", 24), Space(Text("GigaChat", 20, "Ink", true), 10)),
            Space(Text("Анализ резюме, сравнение кандидатов и создание вакансий", 14, "#526080"), top: 10, bottom: 12),
            Link("Открыть помощника", "ИИ-помощник")), 19, "#EEF0FF");
        ai.Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#F0F5FF"),
            (Color)ColorConverter.ConvertFromString("#E6DEFF"), 25);
        var right = Stack(Agenda(meetings), Space(ai, top: 18));
        right.MinWidth = 300;
        var body = Columns((-1.87, left), (18, new Border()), (-1, right));
        body.ColumnDefinitions[2].MinWidth = 300;
        return body;
    }

    private Border Agenda(Interview[] meetings)
    {
        var calendar = Stack();
        void Draw(DateTime date)
        {
            selectedDay = date;
            calendar.Children.Clear();
            var month = date.ToString("MMMM yyyy");
            var arrows = Horizontal(IconButton("Неделей раньше", "ChevronLeft", () =>
            {
                Draw(date.AddDays(-7));
                return Task.CompletedTask;
            }), Space(IconButton("Неделей позже", "ChevronRight", () =>
            {
                Draw(date.AddDays(7));
                return Task.CompletedTask;
            }), 5));
            calendar.Children.Add(Space(Columns((-1, Text(char.ToUpper(month[0]) + month[1..], 15, "Ink", true)),
                (0, arrows)), 18, 0, 16, 10));
            var week = new UniformGrid { Rows = 1 };
            var monday = date.AddDays(-((int)date.DayOfWeek + 6) % 7);
            for (var i = 0; i < 7; i++)
            {
                var day = monday.AddDays(i);
                var active = day == date;
                var weekday = Text(day.ToString("ddd"), 12, active ? "White" : "Muted");
                var number = Text(day.Day.ToString(), 15, active ? "White" : "Ink", true);
                weekday.HorizontalAlignment = number.HorizontalAlignment = HorizontalAlignment.Center;
                var dot = Tile(new Border(), active ? "White" : "Blue", 4, true);
                if (!meetings.Any(m => Local(m.ScheduledAt).Date == day)) dot.Visibility = Visibility.Hidden;
                var button = Clickable(Stack(weekday, Space(number, top: 3), Space(dot, top: 3)),
                    day.ToLongDateString(), () => { Draw(day); return Task.CompletedTask; }, active ? "Blue" : "White");
                button.Padding = new Thickness(0, 7, 0, 6);
                week.Children.Add(Space(button, 1, 0, 1));
            }
            calendar.Children.Add(Space(week, 12, 0, 12, 14));
            calendar.Children.Add(Divider());
            AddRows(calendar, meetings.Where(m => Local(m.ScheduledAt).Date == date)
                .Select(m => MeetingRow(m, this, true)), "На этот день встреч нет");
        }
        Draw(selectedDay);
        return Section("Собеседования", calendar, Link("Все", "Собеседования"));
    }
}

using System.Windows.Controls.Primitives;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private static readonly string[] AvatarColors = ["#26453F", "#313C40", "#3F3836", "#353346"];
    private static Border Divider() => new() { Height = 1, Background = Paint("Line") };

    private static StackPanel Pair(string? title, string? subtitle) =>
        Stack(Text(title, 15, "Ink", true), Space(Text(subtitle, 13, "Muted"), top: 2));

    private static Border Avatar(string name, ulong seed)
    {
        var index = (int)(seed % (ulong)AvatarColors.Length);
        var initials = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s => s[0]));
        var label = Text(initials, 13, "Ink", true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return Tile(label, AvatarColors[index], 36, true);
    }

    private FrameworkElement Badge(string status)
    {
        var color = status switch
        {
            "Отказ" or "Не пройден" => "Error",
            "Закрыта" or "Черновик" or "Отменено" or "Уволен" => "Muted",
            _ => "Mint"
        };
        FrameworkElement marker = status == "Опубликована"
            ? Glyph("Check", color, 17)
            : new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = Paint(color) };
        var label = Text(status == "Отправлен" && Org ? "Новый" : status, 14);
        return Columns((0, Space(marker, right: 10)), (-1, label));
    }

    private static void AddRows(StackPanel parent, IEnumerable<UIElement> rows, string empty = "Нет записей")
    {
        var count = 0;
        foreach (var row in rows)
        {
            if (count++ > 0) parent.Children.Add(Divider());
            parent.Children.Add(row);
            if (count <= 6) Motion.Reveal(row, 30 * count, dy: 6);
        }
        if (count == 0)
        {
            var message = Text(empty, 15, "Muted");
            message.TextAlignment = TextAlignment.Center;
            parent.Children.Add(Space(message, 18, 28, 18, 28));
        }
    }

    private static Button Row(string name, UIElement content, Action open) =>
        RowAsync(name, content, () => { open(); return Task.CompletedTask; });

    private static Button RowAsync(string name, UIElement content, Func<Task> open)
    {
        var button = Clickable(content, name, open);
        button.Padding = new Thickness(16, 9, 16, 9);
        button.MinHeight = 61;
        return button;
    }

    private static Border Section(string title, UIElement body, Button? link = null, UIElement? footer = null)
    {
        var header = Columns((-1, Text(title, 23, "Ink", true)), (0, (UIElement?)link ?? new Border()));
        var panel = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(Space(header, 16, 8, 15, 8));
        if (footer != null)
        {
            DockPanel.SetDock(footer, Dock.Bottom);
            panel.Children.Add(footer);
        }
        panel.Children.Add(body);
        var card = Card(panel, 0);
        card.VerticalAlignment = VerticalAlignment.Stretch;
        return card;
    }

    private Button Link(string name, string target)
    {
        var button = Clickable(Horizontal(Text(name, 15, "Mint", true), Space(Glyph("ArrowUpRight", "Mint", 15), 6)),
            name, () => Navigate(target));
        button.Padding = new Thickness(4, 8, 4, 8);
        return button;
    }

    private UIElement Overview()
    {
        var open = data.Vacancies.Where(v => v.Status == "Опубликована");
        var meetings = data.Interviews.Where(i => i.Status == "Запланировано").ToArray();

        var labels = Columns((-1, Text("Кандидат", 14, "Muted")), (-1, Text("Вакансия", 14, "Muted")),
            (157, Text("Статус", 14, "Muted")));
        var apps = Stack(Space(labels, 16, 1, 16, 8), Divider());
        AddRows(apps, data.Applications.Take(4).Select(a => ApplicationRow(a, this)),
            "Здесь появятся отклики кандидатов на ваши вакансии.");

        var vacancies = Stack(Divider());
        AddRows(vacancies, open.Take(2).Select(VacancyRow), "Пока нет опубликованных вакансий.");
        var create = Command("Создать вакансию", () => VacancyEditor(this), "Plus", true);
        create.MinWidth = 228;
        create.Height = 48;
        var all = Link("Все вакансии", "Вакансии");
        all.HorizontalAlignment = HorizontalAlignment.Left;
        var footer = Stack(Divider(), Space(Columns((-1, all), (0, create)), 12, 9, 12, 9));

        const string prompt = "Открыть помощника";
        var launch = Clickable(Horizontal(Text(prompt, 15, "Ink", true), Space(Glyph("ArrowRight", "Ink", 17), 14)),
            prompt, () => Navigate("ИИ-помощник"), "Page");
        launch.HorizontalAlignment = HorizontalAlignment.Left;
        launch.Padding = new Thickness(22, 14, 22, 14);
        DockPanel.SetDock(launch, Dock.Bottom);
        var text = Stack(Text("GigaChat", 36, "OnMint", true),
            Space(Text("Анализ резюме и подбор кандидатов", 18, "OnMint", true), top: 12));
        var stars = new Viewbox
        {
            MaxHeight = 168, MaxWidth = 176,
            Child = new System.Windows.Shapes.Path
            {
                Data = (Geometry)FindResource("StarCluster"), Fill = Paint("#61083D32")
            }
        };
        var ai = new DockPanel();
        ai.Children.Add(launch);
        ai.Children.Add(Columns((-1.7, text), (-1, Space(stars, left: 12))));
        var assistant = Card(ai, 25, "Feature");
        assistant.VerticalAlignment = VerticalAlignment.Stretch;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.38, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 345 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.45, GridUnitType.Star), MinHeight = 351 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 254 });
        void Place(Border panel, int row, int column)
        {
            Grid.SetRow(panel, row);
            Grid.SetColumn(panel, column);
            grid.Children.Add(panel);
            Motion.Reveal(panel, 40 * grid.Children.Count, dy: 16);
        }
        Place(Section("Последние отклики", apps, Link("Все отклики", "Отклики")), 0, 0);
        Place(Agenda(meetings), 0, 2);
        Place(Section("Активные вакансии", vacancies, footer: footer), 2, 0);
        Place(assistant, 2, 2);
        return grid;
    }

    private Border Agenda(Interview[] meetings)
    {
        var calendar = Stack();
        void Draw(DateTime date)
        {
            var direction = Math.Sign((date - selectedDay).Days);
            selectedDay = date;
            calendar.Children.Clear();
            var month = date.ToString("MMMM yyyy");
            Button WeekArrow(int offset, string title, string icon)
            {
                var arrow = Clickable(Glyph(icon, "Ink", 16), title, () =>
                {
                    Draw(date.AddDays(offset));
                    return Task.CompletedTask;
                });
                arrow.Padding = new Thickness(13, 9, 13, 9);
                arrow.ToolTip = title;
                return arrow;
            }
            var caption = Text(char.ToUpper(month[0]) + month[1..], 16, "Ink", true);
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            var picker = Horizontal(WeekArrow(-7, "Неделей раньше", "ChevronLeft"),
                Space(caption, 17, 0, 17), WeekArrow(7, "Неделей позже", "ChevronRight"));
            picker.HorizontalAlignment = HorizontalAlignment.Center;
            calendar.Children.Add(Space(picker, bottom: 8));
            var week = new UniformGrid { Rows = 1 };
            var monday = date.AddDays(-((int)date.DayOfWeek + 6) % 7);
            for (var i = 0; i < 7; i++)
            {
                var day = monday.AddDays(i);
                var active = day == date;
                var weekday = Text(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(day.ToString("ddd")), 14, "Muted");
                var number = Text(day.Day.ToString(), 16, active ? "OnMint" : "Ink", true);
                weekday.HorizontalAlignment = number.HorizontalAlignment = HorizontalAlignment.Center;
                var dot = new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(3), Background = Paint("Mint") };
                if (!meetings.Any(m => Local(m.ScheduledAt).Date == day)) dot.Visibility = Visibility.Hidden;
                var button = Clickable(number, day.ToLongDateString(), () =>
                {
                    Draw(day);
                    return Task.CompletedTask;
                }, active ? "Mint" : "Transparent");
                button.Height = button.Width = 38;
                week.Children.Add(Space(Stack(weekday, Space(button, top: 3), Space(dot, top: 3)), 1, 0, 1));
            }
            calendar.Children.Add(Space(week, 12, 0, 12, 5));
            calendar.Children.Add(Divider());
            var list = Stack();
            AddRows(list, meetings.Where(m => Local(m.ScheduledAt).Date == date)
                .Select(m => MeetingRow(m, this, true)), "На этот день встреч нет");
            calendar.Children.Add(new ScrollViewer
            {
                Content = list, MaxHeight = 149, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            });
            if (direction != 0) Motion.Reveal(week, dy: 0, dx: 16 * direction);
        }
        Draw(selectedDay);
        return Section("Собеседования", calendar, Link("Все", "Собеседования"));
    }
}

using System.Windows.Threading;

namespace TeacherHiring.Wpf;

public partial class MainWindow : Window
{
    private HiringClient api = null!;
    private Configuration config = null!;
    private Session session = null!;
    private Workspace data = null!;
    private bool Org => session.Role == "Организация";
    private bool Candidate => session.Role == "Кандидат";
    private string page = "";
    private DateTime selectedDay = DateTime.Today;
    private readonly DispatcherTimer noticeTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        noticeTimer.Tick += (_, _) => { Notice.Visibility = Visibility.Collapsed; noticeTimer.Stop(); };
        Closed += (_, _) => { noticeTimer.Stop(); api?.Dispose(); };
    }

    public async Task ConnectAsync(string url)
    {
        api = new HiringClient(url);
        config = await api.Get<Configuration>("config");
        Logout();
    }

    private void Notify(string message)
    {
        noticeTimer.Stop();
        NoticeText.Text = message;
        Notice.Visibility = Visibility.Visible;
        noticeTimer.Start();
    }

    internal void Logout()
    {
        foreach (Window dialog in OwnedWindows.Cast<Window>().ToArray()) dialog.Close();
        api.SetSession(null);
        session = null!;
        data = null!;
        Shell.Visibility = Visibility.Collapsed;
        PageBody.Content = null;
        Welcome.Visibility = Visibility.Visible;
        Notice.Visibility = Visibility.Collapsed;
        Profile.Children.Clear();
        MenuPanel.Children.Clear();
        Organization.Content = null;
        Actions.Children.Clear();
        Welcome.Content = new SignInView(api, config.OrganizationConfigured, Enter);
    }

    private async Task Enter(Session account)
    {
        api.SetSession(account);
        if (account.MustChangePassword)
        {
            var change = new Editor(this, "Смена временного пароля");
            var current = Labelled(change.Body, "Временный пароль", new PasswordBox());
            var next = Labelled(change.Body, "Новый пароль от 8 символов", new PasswordBox());
            change.Submit("Сменить пароль", () => api.Save("auth/change-password",
                new { currentPassword = current.Password, newPassword = next.Password }));
            if (change.ShowDialog() != true) { Logout(); return; }
        }
        if (account.Role == "Организация" && !config.OrganizationConfigured)
            config = config with { OrganizationConfigured = true };
        session = account;
        selectedDay = DateTime.Today;
        try { await Navigate(Org ? "Обзор" : Candidate ? "Вакансии" : "Отклики"); }
        catch { Logout(); throw; }
        Welcome.Content = null;
        Welcome.Visibility = Visibility.Collapsed;
        Shell.Visibility = Visibility.Visible;
    }

    private async Task Navigate(string target)
    {
        Shell.IsEnabled = false;
        try
        {
            data = await Workspace.Load(api, Org);
            page = target;
            Render();
            PageScroll.ScrollToTop();
        }
        finally { Shell.IsEnabled = true; }
    }

    private bool HasNotifications => Org ? data.Applications.Any(a => a.Status == "Отправлен") :
        data.Attempts.Any(a => a.CompletedAt == null && !ClosedApplication(FindApp(a.ApplicationId)));

    private void Render()
    {
        MenuPanel.Children.Clear();
        Profile.Children.Clear();
        Actions.Children.Clear();
        var menus = new (string Name, string Icon, bool Visible)[]
        {
            ("Обзор", "LayoutDashboard", Org), ("Вакансии", "BriefcaseBusiness", Org || Candidate),
            ("Отклики", "Inbox", true), ("Резюме", "FileText", Org || Candidate),
            ("Тесты", "ClipboardList", true), ("Собеседования", "CalendarDays", true),
            ("Сотрудники", "UsersRound", Org), ("ИИ-помощник", "Sparkles", Org)
        };
        foreach (var (name, icon, visible) in menus)
        {
            if (!visible) continue;
            var active = name == page;
            var color = active ? "Blue" : "#526078";
            if (name == "ИИ-помощник") MenuPanel.Children.Add(Space(Divider(), top: 12, bottom: 12));
            var body = Columns((31, Space(Glyph(icon, name == "ИИ-помощник" ? "#8254E8" : color), right: 12)),
                (-1, Text(name, 14, color, active)));
            var button = Clickable(body, name, () => Navigate(name), active ? "LightBlue" : "White");
            button.Padding = new Thickness(12, 12, 12, 12);
            MenuPanel.Children.Add(Space(button, bottom: 4));
        }

        Organization.Content = Card(Columns((45, Space(Tile(Glyph(Org ? "Landmark" : "UserRound", "Blue"),
            "LightBlue", 35), right: 10)), (-1, Pair(Org ? session.OrganizationName ?? "Организация" : session.FullName, Org ? session.Login : session.Role))), 10);
        Profile.Children.Add(Divider());
        Profile.Children.Add(Space(Columns((44, Space(Avatar(session.FullName, 0), right: 8)),
            (-1, Pair(session.FullName, Org ? "Администратор" : session.Role)),
            (0, IconButton("Выйти", "LogOut", () => { Logout(); return Task.CompletedTask; }))), top: 15));

        Heading.Text = page switch
        {
            "Обзор" => "Обзор найма",
            "Резюме" when Org => "База резюме",
            "Тесты" or "Отклики" or "Резюме" when !Org => "Мои " + page.ToLower(),
            _ => page
        };
        var date = DateTime.Today.ToString("dddd, d MMMM yyyy");
        Subtitle.Text = char.ToUpper(date[0]) + date[1..];
        Subtitle.Visibility = page == "Обзор" ? Visibility.Visible : Visibility.Collapsed;
        Actions.Children.Add(Space(IconButton("Обновить", "RefreshCw", () => Navigate(page)), right: 10));
        var bell = IconButton("Уведомления", "Bell", Notifications);
        if (HasNotifications) bell.Background = Paint("LightBlue");
        Actions.Children.Add(bell);
        Button? create = page switch
        {
            "Вакансии" or "Обзор" when Org => Command("Создать вакансию", () => VacancyEditor(this), "Plus", true),
            "Резюме" when Candidate => Command("Создать резюме", () => ResumeEditor(this), "Plus", true),
            "Тесты" when Org => Command("Создать тест", () => TestEditor(this), "Plus", true),
            _ => null
        };
        if (create != null) Actions.Children.Add(Space(create, left: 12));
        PageBody.Content = page switch
        {
            "Обзор" => Overview(),
            "Сотрудники" when Org => DirectoryPage(),
            "ИИ-помощник" => Assistant(),
            _ => ListPage()
        };
    }

    private async Task Notifications()
    {
        await Navigate(page);
        var popup = new Editor(this, "Уведомления");
        if (Org)
            AddRows(popup.Body, data.Applications.Where(a => a.Status == "Отправлен").Select(a => ApplicationRow(a, popup)), "Новых откликов нет");
        else
        {
            foreach (var attempt in data.Attempts.Where(t => t.CompletedAt == null))
                popup.Body.Children.Add(AttemptRow(attempt, popup));
            AddRows(popup.Body, data.Applications.Select(a => ApplicationRow(a, popup)), "Новых уведомлений нет");
        }
        popup.ShowDialog();
    }

    private async Task Commit(Editor editor, Task operation, string message)
    {
        await operation;
        var parent = editor.Owner;
        if (editor.IsVisible) editor.Close();
        while (parent is Editor outer)
        {
            parent = outer.Owner;
            outer.Close();
        }
        Notify(message);
        await Navigate(page);
    }
}

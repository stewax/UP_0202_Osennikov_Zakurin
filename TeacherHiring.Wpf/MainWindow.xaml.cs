using System.Windows.Input;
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
    private (WindowState State, WindowStyle Style, ResizeMode Resize)? beforeFullScreen;
    private readonly DispatcherTimer noticeTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    public MainWindow()
    {
        InitializeComponent();
        UseDarkCaption(this);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        noticeTimer.Tick += (_, _) => { Notice.Visibility = Visibility.Collapsed; noticeTimer.Stop(); };
        Closed += (_, _) => { noticeTimer.Stop(); api?.Dispose(); };
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key != Key.F11 && !(e.Key == Key.Escape && beforeFullScreen != null)) return;

        e.Handled = true;
        if (e.IsRepeat) return;

        // Change the frame in normal mode so Windows keeps the original restore bounds.
        if (beforeFullScreen is { } previous)
        {
            WindowState = WindowState.Normal;
            WindowStyle = previous.Style;
            ResizeMode = previous.Resize;
            WindowState = previous.State;
            beforeFullScreen = null;
        }
        else
        {
            beforeFullScreen = (WindowState, WindowStyle, ResizeMode);
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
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
        Motion.Reveal(Notice, dy: 20);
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
        WelcomeScroll.Visibility = Visibility.Visible;
        Notice.Visibility = Visibility.Collapsed;
        Profile.Children.Clear();
        MenuPanel.Children.Clear();
        Organization.Text = "";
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
        WelcomeScroll.Visibility = Visibility.Collapsed;
        Shell.Visibility = Visibility.Visible;
        Motion.Reveal(Shell, dy: 6);
    }

    private async Task Navigate(string target)
    {
        Shell.IsEnabled = false;
        Loading.Visibility = Visibility.Visible;
        Loading.IsIndeterminate = SystemParameters.ClientAreaAnimation;
        try
        {
            data = await Workspace.Load(api, Org);
            page = target;
            Render();
            PageScroll.ScrollToTop();
        }
        finally
        {
            Loading.IsIndeterminate = false;
            Loading.Visibility = Visibility.Collapsed;
            Shell.IsEnabled = true;
        }
    }

    private bool HasNotifications => Org ? data.Applications.Any(a => a.Status == "Отправлен") :
        data.Attempts.Any(a => a.CompletedAt == null && !ClosedApplication(FindApp(a.ApplicationId)));

    private void Render()
    {
        MenuPanel.Children.Clear();
        MenuPanel.ColumnDefinitions.Clear();
        Profile.Children.Clear();
        Actions.Children.Clear();
        var menus = new (string Name, string Icon, bool Visible)[]
        {
            ("Обзор", "House", Org), ("Вакансии", "BriefcaseBusiness", Org || Candidate),
            ("Отклики", "Inbox", true), ("Резюме", "FileText", Org || Candidate),
            ("Тесты", "ClipboardList", true), ("Собеседования", "CalendarDays", true),
            ("Сотрудники", "UsersRound", Org), ("ИИ-помощник", "Sparkles", Org)
        };
        foreach (var (name, icon, visible) in menus)
        {
            if (!visible) continue;
            var active = name == page;
            var body = Horizontal(Glyph(icon, active ? "OnMint" : "Mint", 20),
                Space(Text(name, 16, active ? "OnMint" : "Ink", active), left: 9));
            var fit = new Viewbox { Child = body, StretchDirection = StretchDirection.DownOnly, Height = 23 };
            var button = Clickable(fit, name, () => Navigate(name), active ? "Mint" : "Transparent");
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Padding = new Thickness(7, 10, 7, 10);
            if (active) Motion.Reveal(button, dy: 4);
            Grid.SetColumn(button, MenuPanel.Children.Count);
            MenuPanel.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(7 + name.Length, GridUnitType.Star)
            });
            MenuPanel.Children.Add(button);
        }

        Organization.Text = session.OrganizationName ?? (Org ? "Организация" : session.Role);
        Profile.Children.Add(Space(IconButton("Обновить", "RefreshCw", () => Navigate(page)), right: 12));
        var bell = IconButton("Уведомления", "Bell", Notifications);
        if (HasNotifications)
        {
            if (bell.Content is Viewbox icon) Motion.Ring(icon);
            bell.Background = Paint("MintDark");
        }
        Profile.Children.Add(Space(bell, right: 20));
        var account = Pair(session.FullName, Org ? "Администратор" : session.Role);
        account.MaxWidth = 240;
        Profile.Children.Add(Horizontal(Space(Avatar(session.FullName, 0), right: 10), account));
        Profile.Children.Add(Space(IconButton("Выйти", "LogOut", () => { Logout(); return Task.CompletedTask; }), left: 12));

        Heading.Text = page switch
        {
            "Обзор" => "Обзор найма",
            "Резюме" when Org => "База резюме",
            "Тесты" or "Отклики" or "Резюме" when !Org => "Мои " + page.ToLower(),
            _ => page
        };
        if (page == "Обзор")
        {
            var date = DateTime.Today.ToString("dddd, d MMMM yyyy");
            Actions.Children.Add(Horizontal(Glyph("CalendarDays", "Mint"),
                Space(Text(char.ToUpper(date[0]) + date[1..], 16, "Ink"), left: 9)));
        }
        Button? create = page switch
        {
            "Вакансии" when Org => Command("Создать вакансию", () => VacancyEditor(this), "Plus", true),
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
        Motion.Reveal(Heading, dy: 0, dx: -10);
        if (page != "Обзор") Motion.Reveal(PageBody);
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

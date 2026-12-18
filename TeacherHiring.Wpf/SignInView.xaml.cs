namespace TeacherHiring.Wpf;

public partial class SignInView : UserControl
{
    private readonly HiringClient api;
    private readonly Func<Session, Task> enter;
    private readonly bool organizationConfigured;

    private string Profile => Organization.IsChecked == true ? "organization" :
        Employee.IsChecked == true ? "employee" : "candidate";

    internal SignInView(HiringClient api, bool organizationConfigured, Func<Session, Task> enter)
    {
        InitializeComponent();
        this.api = api;
        this.enter = enter;
        this.organizationConfigured = organizationConfigured;
        Candidate.Checked += ChangeProfile;
        Organization.Checked += ChangeProfile;
        Employee.Checked += ChangeProfile;
        Loaded += (_, _) =>
        {
            Motion.Reveal(this);
            Motion.Reveal(Artwork, 100, dy: 20);
            Motion.Reveal(Form, 65, dy: 0, dx: 16);
            Login.Focus();
        };
    }

    private void ChangeProfile(object sender, RoutedEventArgs args)
    {
        Error.Text = "";
        Password.Clear();
        Login.Clear();
        LoginLabel.Text = Profile == "employee" ? "Табельный номер" : "Электронная почта";
        var register = Profile == "candidate" || (Profile == "organization" && !organizationConfigured);
        Create.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
        Create.Content = Profile == "candidate" ? "Регистрация кандидата" : "Настроить профиль организации";
        Hint.Visibility = register ? Visibility.Collapsed : Visibility.Visible;
        Hint.Text = Profile == "employee" ? "Введите табельный номер и пароль сотрудника." :
            "Используйте учётную запись вашей организации.";
        Motion.Reveal(LoginLabel, dy: 5);
        Motion.Reveal(Hint, dy: 6);
        Motion.Reveal(Create, dy: 6);
        Login.Focus();
    }

    private async void SignIn(object sender, RoutedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(Login.Text) || Password.Password.Length == 0)
        {
            Error.Text = "Заполните оба поля.";
            Motion.Shake(Form);
            return;
        }
        Error.Text = "";
        IsEnabled = false;
        Submit.Content = "Вход…";
        try
        {
            var account = await api.Post<Session>($"auth/{Profile}/login",
                new { login = Login.Text.Trim(), password = Password.Password });
            Password.Clear();
            await enter(account);
        }
        catch (Exception ex) { Error.Text = ex.Message; Motion.Shake(Form); }
        finally { IsEnabled = true; Submit.Content = "Войти"; }
    }

    private void Register(object sender, RoutedEventArgs args)
    {
        var organization = Profile == "organization";
        if (Profile == "employee" || (organization && organizationConfigured)) return;
        var editor = new Editor(Window.GetWindow(this),
            organization ? "Учётная запись организации" : "Регистрация кандидата");
        var first = Field(editor.Body, organization ? "Имя ответственного" : "Имя");
        var last = Field(editor.Body, organization ? "Фамилия ответственного" : "Фамилия");
        var middle = Field(editor.Body, "Отчество (при наличии)");
        var email = Field(editor.Body, "Электронная почта", Login.Text.Trim());
        var phone = Field(editor.Body, "Телефон (необязательно)");
        var password = Labelled(editor.Body, "Пароль от 8 символов", new PasswordBox());
        var repeat = Labelled(editor.Body, "Повторите пароль", new PasswordBox());
        editor.Submit("Создать профиль", async () =>
        {
            if (password.Password != repeat.Password)
                throw new InvalidOperationException("Пароли не совпадают.");
            var account = await api.Post<Session>($"auth/{Profile}/register", new
            {
                firstName = Required(first), lastName = Required(last),
                middleName = middle.Text.Trim(), phone = phone.Text.Trim(),
                email = Required(email), password = password.Password
            });
            await enter(account);
        });
        editor.ShowDialog();
    }
}

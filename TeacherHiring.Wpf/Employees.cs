namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private Button EmployeeRow(Staff employee)
    {
        var content = Columns(
            (50, Space(Avatar(employee.FullName, employee.EmployeeId), right: 14)),
            (-1.5, Space(Pair(employee.FullName, employee.Position), right: 12)),
            (-1, Space(Text(employee.EmploymentType, 13, "Muted"), right: 12)),
            (110, Space(Text(string.IsNullOrWhiteSpace(employee.PersonnelNumber)
                ? "—" : "№ " + employee.PersonnelNumber), right: 10)),
            (100, Text(employee.HireDate.ToString("dd.MM.yyyy"))),
            (16, Glyph("ChevronRight", "Muted", 14)));
        var row = RowAsync("Карточка сотрудника " + employee.FullName, content,
            () => OpenEmployee(employee.EmployeeId));
        row.ToolTip = "Открыть карточку сотрудника";
        return row;
    }

    private async Task OpenEmployee(ulong id)
    {
        var account = session;
        if (account?.Role != "Организация") return;
        var employee = await api.Get<Employee>($"employees/{id}");
        if (!ReferenceEquals(session, account) || page != "Сотрудники" || !IsVisible) return;

        var dialog = new Editor(this, "Карточка сотрудника") { Width = 620 };
        dialog.Body.Children.Add(EmployeeProfile(employee));
        if (employee.ApplicationId is ulong applicationId &&
            data.Applications.FirstOrDefault(a => a.ApplicationId == applicationId) is { } application)
        {
            dialog.Footer.Children.Add(Space(Command("Открыть отклик",
                () => ApplicationDetails(dialog, application), "FileText"), left: 10));
        }
        dialog.ShowDialog();
    }

    private StackPanel EmployeeProfile(Employee employee)
    {
        var user = employee.User;
        var name = string.Join(" ", new[] { user?.LastName, user?.FirstName, user?.MiddleName }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        if (name.Length == 0) name = $"Сотрудник № {employee.EmployeeId}";

        var header = Columns(
            (48, Space(Avatar(name, employee.EmployeeId), right: 12)),
            (-1, Space(Stack(Text(name, 17, "Ink", true),
                Space(Text(employee.PositionName, 14, "Muted"), top: 3)), right: 10)),
            (0, Badge(employee.EmploymentStatus)));
        var panel = Stack(Card(header, 15, "#F5F8FF"));

        void Group(string title)
        {
            panel.Children.Add(Space(Text(title, 16, "Ink", true), top: 18, bottom: 8));
            panel.Children.Add(Space(Divider(), bottom: 4));
        }
        void Info(string label, string? value)
        {
            panel.Children.Add(Space(Columns((175, Text(label, 13, "Muted")),
                (-1, Text(string.IsNullOrWhiteSpace(value) ? "—" : value))), top: 7));
        }

        Group("Контакты");
        Info("Телефон", user?.Phone);
        Info("Электронная почта", user?.Email);

        Group("Условия работы");
        Info("Табельный номер", employee.PersonnelNumber);
        Info("Занятость", employee.EmploymentType);
        Info("Зарплата", employee.Salary is decimal salary ? $"{salary:N2} ₽" : null);
        Info("Дата приёма", employee.HireDate.ToString("dd.MM.yyyy"));
        Info("Окончание договора", employee.ContractEndDate?.ToString("dd.MM.yyyy"));
        if (employee.DismissalDate.HasValue || employee.EmploymentStatus == "Уволен")
            Info("Дата увольнения", employee.DismissalDate?.ToString("dd.MM.yyyy"));
        Info("Заметки", employee.Notes);

        Group("Учётные данные");
        Info("Логин", user?.Login);
        Info("ID сотрудника", employee.EmployeeId.ToString());
        Info("ID пользователя", employee.UserId.ToString());
        if (employee.ApplicationId.HasValue) Info("ID отклика", employee.ApplicationId.ToString());
        if (employee.CreatedAt is DateTime created) Info("Запись создана", Local(created).ToString("dd.MM.yyyy HH:mm"));
        if (employee.UpdatedAt is DateTime updated) Info("Запись обновлена", Local(updated).ToString("dd.MM.yyyy HH:mm"));
        return panel;
    }
}

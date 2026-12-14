using System.Diagnostics;
using System.Net.Http;

namespace TeacherHiring.Wpf;

public partial class MainWindow
{
    private void ApplicationDetails(Window owner, ApplicationInfo app)
    {
        var editor = new Editor(owner, Org ? NameOf(app) : app.Vacancy?.Title ?? "Отклик");
        var panel = editor.Body;
        panel.Children.Add(Badge(app.Status));
        Detail(panel, "Вакансия", app.Vacancy?.Title);
        Detail(panel, "Сопроводительное письмо", app.CoverLetter);
        if (Org && !ClosedApplication(app))
        {
            Task Update(string status) => Commit(editor, api.Send<object>(HttpMethod.Patch,
                $"applications/{app.ApplicationId}/status", status), "Статус изменён");
            var actions = Buttons(
                Command("Назначить тест", () => AssignTest(editor, app), "ClipboardList"),
                Command("Собеседование", () => Schedule(editor, app), "CalendarDays"),
                Command("Принять на работу", () => Hire(editor, app), "UserRoundCheck", true));
            if (app.Status == "Отправлен")
                actions.Children.Add(Space(ActionButton("На рассмотрение", () => Update("Просмотрен")), top: 8));
            actions.Children.Add(Space(ActionButton("Отказать", async () =>
            {
                if (MessageBox.Show(editor, "Отказать по этому отклику?", NameOf(app), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    await Update("Отказ");
            }, plain: true), top: 8));
            panel.Children.Add(Space(actions, top: 10, bottom: 10));
        }
        foreach (var t in data.Attempts.Where(t => t.ApplicationId == app.ApplicationId))
            panel.Children.Add(AttemptRow(t, editor));
        foreach (var m in data.Interviews.Where(m => m.ApplicationId == app.ApplicationId))
            panel.Children.Add(MeetingRow(m, editor));
        var resume = Attached(app);
        if (Org && resume != null) AddResume(editor, resume);
        else Detail(panel, "Резюме", resume?.ResumeTitle ?? "Резюме не прикреплено");
        editor.ShowDialog();
    }

    private void Schedule(Window owner, ApplicationInfo app)
    {
        var editor = new Editor(owner, "Назначить собеседование");
        Detail(editor.Body, "Отклик", Caption(app));
        var proposed = DateTime.Today.AddDays(1).AddHours(10);
        var occupied = data.Interviews.Where(i => i.Status == "Запланировано" && i.OrganizerId == session.UserId)
            .Select(i => Local(i.ScheduledAt)).ToHashSet();
        while (occupied.Contains(proposed))
        {
            proposed = proposed.AddMinutes(30);
            if (proposed.Hour >= 18) proposed = proposed.Date.AddDays(1).AddHours(10);
        }
        var date = Labelled(editor.Body, "Дата", new DatePicker
        {
            DisplayDateStart = DateTime.Today, SelectedDate = proposed.Date, Padding = new Thickness(7)
        });
        var time = Field(editor.Body, "Местное время, ЧЧ:ММ", proposed.ToString("HH:mm"));
        var location = Field(editor.Body, "Место встречи");
        var link = Field(editor.Body, "Ссылка на видеовстречу");
        editor.Submit("Назначить", () =>
        {
            if (date.SelectedDate == null || !TimeOnly.TryParse(Required(time), out var start))
                throw new InvalidOperationException("Проверьте дату и время.");
            var scheduled = date.SelectedDate.Value.Date + start.ToTimeSpan();
            if (scheduled <= DateTime.Now) throw new InvalidOperationException("Выберите будущее время.");
            if (!string.IsNullOrWhiteSpace(link.Text) && !ValidMeetingLink(link.Text))
                throw new InvalidOperationException("Нужна ссылка HTTP или HTTPS.");
            selectedDay = scheduled.Date;
            return Commit(editor, api.Save("interviews", new
            {
                app.ApplicationId, scheduledAt = scheduled.ToUniversalTime(),
                location = location.Text.Trim(), meetingUrl = link.Text.Trim()
            }), "Собеседование назначено");
        });
        editor.ShowDialog();
    }

    private static bool ValidMeetingLink(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private void MeetingEditor(Window owner, Interview meeting)
    {
        var app = FindApp(meeting.ApplicationId);
        var editor = new Editor(owner, "Собеседование");
        Detail(editor.Body, "Отклик", Caption(app));
        Detail(editor.Body, "Дата и время", Local(meeting.ScheduledAt).ToString("dd MMMM yyyy, HH:mm"));
        Detail(editor.Body, "Место встречи", meeting.Location);
        if (ValidMeetingLink(meeting.MeetingUrl))
        {
            editor.Body.Children.Add(Buttons(Command("Открыть видеовстречу", () =>
                Process.Start(new ProcessStartInfo(new Uri(meeting.MeetingUrl!).AbsoluteUri) { UseShellExecute = true }), "Video")));
        }
        if (owner == this)
            editor.Body.Children.Add(Buttons(Command("Открыть отклик", () => ApplicationDetails(editor, app), "Inbox")));
        if (Org && meeting.Status == "Запланировано")
        {
            var status = Select(editor.Body, "Статус", ["Запланировано", "Проведено", "Отменено"]);
            var feedback = Field(editor.Body, "Внутренняя заметка", meeting.Feedback, 4);
            editor.Submit("Сохранить", () => Commit(editor, api.Save($"interviews/{meeting.InterviewId}",
                new { meeting.InterviewId, status = status.Text, feedback = feedback.Text }, true), "Встреча обновлена"));
        }
        else
        {
            Detail(editor.Body, "Статус", meeting.Status);
            if (Org) Detail(editor.Body, "Заметка", meeting.Feedback);
        }
        editor.ShowDialog();
    }

    private void Hire(Window owner, ApplicationInfo app)
    {
        var editor = new Editor(owner, "Принять на работу");
        Detail(editor.Body, "Кандидат", NameOf(app));
        var number = Field(editor.Body, "Табельный номер");
        var position = Field(editor.Body, "Должность", app.Vacancy?.Title);
        var type = Select(editor.Body, "Занятость", EmploymentTypes,
            data.Vacancies.FirstOrDefault(v => v.VacancyId == app.VacancyId)?.EmploymentType);
        editor.Body.Children.Add(Space(Text("После оформления сотрудник входит по табельному номеру. Временный пароль появится один раз.",
            13, "Muted"), top: 16));
        editor.Submit("Оформить сотрудника", async () =>
        {
            var result = await api.Post<Credentials>($"applications/{app.ApplicationId}/hire",
                new { personnelNumber = Required(number), positionName = Required(position), employmentType = type.Text });
            ShowText(this, "Сотрудник принят", $"Логин: {result.Login}\nВременный пароль: {result.TemporaryPassword}");
            await Commit(editor, Task.CompletedTask, "Сотрудник принят на работу");
        });
        editor.ShowDialog();
    }
}

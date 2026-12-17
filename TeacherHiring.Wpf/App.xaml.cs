using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using Microsoft.AspNetCore.Builder;
using TeacherHiring.Api.Services;

namespace TeacherHiring.Wpf;

public partial class App : System.Windows.Application
{
    private WebApplication? server;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        OperationLog.Client.Write("app.started");
        DispatcherUnhandledException += (_, args) =>
            OperationLog.Client.Write("app.unhandled", error: args.Exception);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        string? address = null;
        try
        {
            var url = ServerAddress();
            if (url.Equals("local", StringComparison.OrdinalIgnoreCase))
            {
                server = await StartLocalAsync();
                url = server.Urls.Single();
            }
            address = url;
            await window.ConnectAsync(address);
            OperationLog.Client.Write(server == null ? "connected.remote" : "connected.local");
        }
        catch (Exception ex)
        {
            OperationLog.Client.Write("startup.failure", error: ex);
            var message = ex switch
            {
                HttpRequestException or TaskCanceledException when address != null =>
                    $"Не удалось подключиться к {address}. Проверьте запуск API и доступ к сети. Адрес сервера задаётся в clientsettings.json или TEACHER_HIRING_URL.",
                JsonException when address == null => "Проверьте формат clientsettings.json и поле ApiUrl.",
                MySqlConnector.MySqlException { Number: 1045 } =>
                    "MySQL отклонил вход. Задайте пользователя и пароль в ConnectionStrings__DefaultConnection и перезапустите приложение.",
                MySqlConnector.MySqlException { Number: 1044 or 1142 } =>
                    "Недостаточно прав в MySQL. Проверьте доступ к базе teacher_hiring и права на создание таблиц.",
                MySqlConnector.MySqlException =>
                    "Проверьте, что MySQL запущен. По умолчанию используется 127.0.0.1:3306 и база teacher_hiring. Другие параметры можно задать в ConnectionStrings__DefaultConnection.",
                _ => ex.GetBaseException().Message
            };
            MessageBox.Show(window, message, "ПедКадры — ошибка запуска",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    internal static string ServerAddress()
    {
        var url = Environment.GetEnvironmentVariable("TEACHER_HIRING_URL");
        if (string.IsNullOrWhiteSpace(url))
        {
            var path = Path.Combine(AppContext.BaseDirectory, "clientsettings.json");
            using var settings = JsonDocument.Parse(File.ReadAllText(path));
            if (settings.RootElement.TryGetProperty("ApiUrl", out var value)) url = value.GetString();
        }
        url = url?.Trim();
        if (string.Equals(url, "local", StringComparison.OrdinalIgnoreCase)) return "local";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("Укажите URL сервера в clientsettings.json или TEACHER_HIRING_URL.");

        var root = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        foreach (var suffix in new[] { "/swagger/index.html", "/swagger", "/api" })
            if (root.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return root[..^suffix.Length];
        return root;
    }

    private static async Task<WebApplication> StartLocalAsync()
    {
        var app = await HiringServer.CreateAsync(new WebApplicationOptions
        {
            ApplicationName = typeof(HiringServer).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = "Development"
        }, config => config["urls"] = "http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        OperationLog.Client.Write("app.stopping");
        if (server != null)
        {
            Task.Run(async () =>
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }).GetAwaiter().GetResult();
        }
        base.OnExit(e);
    }
}

using System.Globalization;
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
        try
        {
            var url = Environment.GetEnvironmentVariable("TEACHER_HIRING_URL");
            if (string.IsNullOrWhiteSpace(url))
            {
                server = await StartLocalAsync();
                url = server.Urls.Single();
            }
            await window.ConnectAsync(url);
            OperationLog.Client.Write(server == null ? "connected.remote" : "connected.local");
        }
        catch (Exception ex)
        {
            OperationLog.Client.Write("startup.failure", error: ex);
            var message = ex is MySqlConnector.MySqlException
                ? "Не удалось подключиться к MySQL. Проверьте запуск MySQL в OSPanel и настройки исходного проекта."
                : ex.GetBaseException().Message;
            MessageBox.Show(window, message, "ПедКадры — ошибка запуска",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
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

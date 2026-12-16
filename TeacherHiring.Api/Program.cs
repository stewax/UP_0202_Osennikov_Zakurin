using System.Text;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Services;

try
{
    var application = await HiringServer.CreateAsync(new WebApplicationOptions { Args = args });
    await application.RunAsync();
}
catch (Exception ex)
{
    OperationLog.Api.Write("host.failure", error: ex);
    throw;
}

public static class HiringServer
{
    public static async Task<WebApplication> CreateAsync(WebApplicationOptions options,
        Action<ConfigurationManager>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(options);
        configure?.Invoke(builder.Configuration);
        var config = builder.Configuration;
        if (config.GetValue<bool>("IncludeWifiHosts"))
        {
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                                  adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                .Where(entry => entry.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(entry => entry.Address.ToString());
            var hosts = (config["AllowedHosts"] ?? "localhost").Split(';', StringSplitOptions.RemoveEmptyEntries);
            config["AllowedHosts"] = string.Join(';', hosts.Union(addresses));
        }
        DatabaseSetup.LoadOriginalSettings(config);
        var connection = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Укажите строку подключения MySQL в ConnectionStrings__DefaultConnection или путь к исходному appsettings.json в TEACHER_HIRING_SETTINGS.");
        var version = ServerVersion.AutoDetect(connection);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddDbContext<TeacherHiringContext>(options => options.UseMySql(connection, version));

        if (string.IsNullOrWhiteSpace(config["Jwt:Key"]))
            config["Jwt:Key"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        var jwtKey = config["Jwt:Key"]!;

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal!;
                        var db = context.HttpContext.RequestServices.GetRequiredService<TeacherHiringContext>();
                        if (!ulong.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
                        {
                            context.Fail("Некорректный профиль.");
                            return;
                        }
                        var account = await db.Users.Where(u => u.UserId == id)
                            .Select(u => new { u.Login, u.Role!.RoleName, u.MustChangePassword }).FirstOrDefaultAsync();
                        if (account == null || !principal.IsInRole(account.RoleName) || principal.Identity?.Name != account.Login ||
                            (account.MustChangePassword && context.Request.Path != "/api/auth/change-password"))
                            context.Fail("Войдите в профиль заново.");
                    }
                };
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = builder.Configuration["Jwt:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = builder.Configuration["Jwt:Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        builder.Services.AddAuthorization();

        // Настройка HTTP клиентов для GigaChat
        builder.Services.AddHttpClient("gigachat-auth", client =>
        {
            client.BaseAddress = new Uri("https://ngw.devices.sberbank.ru:9443");
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Accept.Add(
                new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        }).ConfigurePrimaryHttpMessageHandler(CreateGigaChatHandler);

        builder.Services.AddHttpClient("gigachat-api", client =>
        {
            client.BaseAddress = new Uri("https://gigachat.devices.sberbank.ru");
            client.Timeout = TimeSpan.FromSeconds(90);
            client.DefaultRequestHeaders.Accept.Add(
                new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        }).ConfigurePrimaryHttpMessageHandler(CreateGigaChatHandler);

        builder.Services.AddScoped<GigaChatService>();

        builder.Services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
            });

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.CustomSchemaIds(type => type.FullName?.Replace("+", "."));
        });

        var app = builder.Build();
        app.Lifetime.ApplicationStarted.Register(() => OperationLog.Api.Write("host.started"));
        app.Lifetime.ApplicationStopped.Register(() => OperationLog.Api.Write("host.stopped"));
        app.UseMiddleware<RequestLoggingMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TeacherHiringContext>();
            await DatabaseSetup.Initialize(db);
        }

        if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
        app.Use(async (context, next) =>
        {
            try { await next(); }
            catch (DbUpdateException)
            {
                context.Response.StatusCode = 409;
                await context.Response.WriteAsJsonAsync(new { message = "Конфликт данных. Проверьте записи и обновите список." });
            }
        });
        app.MapGet("/api/config", async (TeacherHiringContext db) => new
        {
            organizationConfigured = await db.Users.AnyAsync(u => u.Role!.RoleName == "Организация"),
            ai = !string.IsNullOrWhiteSpace(config["GigaChat:AuthorizationKey"] ?? config["GIGACHAT_AUTHORIZATION_KEY"])
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }


    static HttpClientHandler CreateGigaChatHandler() => new()
    {
        AllowAutoRedirect = false,
        ServerCertificateCustomValidationCallback = (_, _, chain, errors) =>
        {
            if (errors == SslPolicyErrors.None) return true;
            // Only accept the Russian Trusted Root CA for these two clients.
            // Hostname, expiry and all other chain errors remain fatal.
            const string root = "D26D2D0231B7C39F92CC738512BA54103519E4405D68B5BD703E9788CA8ECF31";
            return errors == SslPolicyErrors.RemoteCertificateChainErrors &&
                chain?.ChainStatus is [{ Status: X509ChainStatusFlags.UntrustedRoot }] &&
                chain.ChainElements.Count >= 2 &&
                chain.ChainElements[^1].Certificate.GetCertHashString(HashAlgorithmName.SHA256) == root;
        }
    };
}

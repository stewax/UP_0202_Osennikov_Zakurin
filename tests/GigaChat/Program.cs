using TeacherHiring.Api.Services;

// Exercise the file lookup without using real settings, MySQL or the GigaChat network.
var temp = Directory.CreateTempSubdirectory();
try
{
    var api = temp.CreateSubdirectory("TeacherHiring.Api");
    var output = api.CreateSubdirectory("bin/Release/net8.0").FullName;
    var client = temp.CreateSubdirectory("TeacherHiring.Wpf/bin/Debug/net8.0-windows").FullName;
    File.WriteAllText(Path.Combine(api.FullName, "TeacherHiring.Api.csproj"), "");
    var path = Path.Combine(api.FullName, "appsettings.Local.json");
    var config = new ConfigurationManager();

    void Check(string root, string? expected, string message)
    {
        if (GigaChatKey.Read(config, root) != expected)
            throw new InvalidOperationException(message);
        Console.WriteLine("OK " + message);
    }

    Check(output, null, "no settings");
    config["GIGACHAT_AUTHORIZATION_KEY"] = "fallback";
    File.WriteAllText(path, """{"GigaChat":{"AuthorizationKey":""}}""");
    Check(output, "fallback", "blank template preserves previous configuration");
    File.WriteAllText(path, """{"GigaChat":{"AuthorizationKey":"  first  "}}""");
    Check(output, "first", "file overrides environment");
    Check(client, "first", "embedded API");
    File.WriteAllText(path, """{"GigaChat":{"AuthorizationKey":"second"}}""");
    Check(output, "second", "reload on next request");
    File.WriteAllText(path, "{");
    Check(output, null, "invalid JSON does not block startup");
    File.WriteAllText(Path.Combine(output, "appsettings.Local.json"), """{"GigaChat":{"AuthorizationKey":"deployed"}}""");
    Check(output, "deployed", "settings beside executable");
}
finally
{
    temp.Delete(recursive: true);
}

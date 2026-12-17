using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace TeacherHiring.Api.Services;

// Keep the framework's Host filter and refresh only the server's own LAN addresses.
internal sealed class NetworkHosts : IOptionsChangeTokenSource<HostFilteringOptions>, IDisposable
{
    private ConfigurationReloadToken changed = new();
    public string Name => Options.DefaultName;
    public IChangeToken GetChangeToken() => Volatile.Read(ref changed);

    public NetworkHosts() => NetworkChange.NetworkAddressChanged += OnAddressChanged;
    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnAddressChanged;

    private void OnAddressChanged(object? sender, EventArgs args) =>
        Interlocked.Exchange(ref changed, new ConfigurationReloadToken()).OnReload();

    public static void Register(IServiceCollection services)
    {
        services.AddSingleton<IOptionsChangeTokenSource<HostFilteringOptions>, NetworkHosts>();
        services.PostConfigure<HostFilteringOptions>(options =>
        {
            var hosts = new HashSet<string>(options.AllowedHosts, StringComparer.OrdinalIgnoreCase)
            {
                Environment.MachineName, Dns.GetHostName()
            };
            foreach (var (_, address) in Addresses()) hosts.Add(address);
            options.AllowedHosts = hosts.ToList();
        });
    }

    private static IEnumerable<(string Adapter, string Address)> Addresses()
    {
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                adapter.NetworkInterfaceType is not (NetworkInterfaceType.Wireless80211 or
                    NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or
                    NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx))
                continue;
            foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                if (entry.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !entry.Address.Equals(IPAddress.Any) && !IPAddress.IsLoopback(entry.Address))
                    yield return (adapter.Name, entry.Address.ToString());
        }
    }

    public static void ShowSwaggerLinks(WebApplication app)
    {
        foreach (var url in app.Urls)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "http") continue;
            if (uri.Host is not ("0.0.0.0" or "[::]")) continue;
            app.Logger.LogInformation("Swagger на сервере — http://localhost:{Port}/swagger/index.html", uri.Port);
            foreach (var (adapter, address) in Addresses())
                app.Logger.LogInformation("Swagger · {Adapter} — http://{Address}:{Port}/swagger/index.html",
                    adapter, address, uri.Port);
        }
    }
}

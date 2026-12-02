using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Everboot.Configuration;
using Microsoft.Extensions.Logging;

namespace Everboot.Services;

internal sealed record LocalNetworkAddress(string InterfaceName, string InterfaceId, IPAddress Address, bool HasGateway);

internal static class ServerAddressResolver
{
    public static bool IsAutomatic(string? address) =>
        string.IsNullOrWhiteSpace(address) || string.Equals(address, "auto", StringComparison.OrdinalIgnoreCase);

    public static void Configure(EverbootOptions options, ILogger logger)
    {
        Apply(options, () =>
        {
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(nic =>
                {
                    var properties = nic.GetIPProperties();
                    return properties.UnicastAddresses.Select(address => new LocalNetworkAddress(nic.Name, nic.Id, address.Address,
                        properties.GatewayAddresses.Any(gateway => IsUsable(gateway.Address))));
                }).ToArray();
            IPAddress? routeAddress = null;
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
                routeAddress = (socket.LocalEndPoint as IPEndPoint)?.Address;
            }
            catch (SocketException) { }
            var selected = Select(addresses, routeAddress, options.Network.InterfaceName);
            logger.LogInformation("Automatic network address selected: {Address} on interface {Interface}; restart after network address changes",
                selected.Address, selected.InterfaceName);
            return selected.Address;
        });
    }

    internal static void Apply(EverbootOptions options, Func<IPAddress> resolve)
    {
        var address = new Lazy<IPAddress>(resolve);
        if ((options.Dhcp.Enabled || options.Nfs.Enabled) && IsAutomatic(options.Dhcp.ServerAddress))
            options.Dhcp.ServerAddress = address.Value.ToString();
        if (string.Equals(options.Tftp.BindAddress, "auto", StringComparison.OrdinalIgnoreCase))
            options.Tftp.BindAddress = address.Value.ToString();
        if (options.Nfs.Enabled && string.Equals(options.Nfs.BindAddress, "auto", StringComparison.OrdinalIgnoreCase))
            options.Nfs.BindAddress = address.Value.ToString();
    }

    internal static LocalNetworkAddress Select(IEnumerable<LocalNetworkAddress> addresses, IPAddress? routeAddress, string? interfaceName)
    {
        var candidates = addresses.Where(item => IsUsable(item.Address)).ToArray();
        if (!string.IsNullOrWhiteSpace(interfaceName))
        {
            candidates = candidates.Where(item => string.Equals(item.InterfaceName, interfaceName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.InterfaceId, interfaceName, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (candidates.Length == 0)
                throw new InvalidOperationException("The configured Everboot:Network:InterfaceName has no usable IPv4 address.");
        }
        var routed = candidates.FirstOrDefault(item => item.Address.Equals(routeAddress));
        if (routed is not null) return routed;
        var preferred = candidates.Where(item => item.HasGateway).ToArray();
        if (preferred.Length == 1) return preferred[0];
        if (candidates.Length == 1) return candidates[0];
        throw new InvalidOperationException("Automatic IPv4 selection is unavailable or ambiguous. Set Everboot:Network:InterfaceName or explicit DHCP and listener address overrides.");
    }

    private static bool IsUsable(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] != 0 && bytes[0] < 224 && !(bytes[0] == 169 && bytes[1] == 254);
    }
}

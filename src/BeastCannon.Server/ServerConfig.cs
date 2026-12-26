using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BeastCannon.Server;

public sealed class ServerConfig
{
    public string BindAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 8088;
    public int UdpPort { get; set; } = 47777;
    public bool Headless { get; set; }
    public bool DisableQr { get; set; }
    public bool DisableDiscovery { get; set; }
    public bool SelfTest { get; set; }
    public int MaxRooms { get; set; } = 16;
    public float TurnDurationSeconds { get; set; } = 15f;
    public int DiscoveryBeaconIntervalMs { get; set; } = 3000;
    public string ServerName { get; set; } = Environment.MachineName;
    public string DataDir { get; set; } = ResolveDefaultDataDir();

    public static ServerConfig Parse(string[] args)
    {
        var cfg = new ServerConfig();
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--port" or "-p":
                    if (TryReadInt(args, ref i, out int port) && port > 0 && port <= 65535)
                        cfg.Port = port;
                    else
                        throw new ArgumentException($"Invalid value for {arg}");
                    break;
                case "--udp-port":
                    if (TryReadInt(args, ref i, out int udpPort) && udpPort > 0 && udpPort <= 65535)
                        cfg.UdpPort = udpPort;
                    else
                        throw new ArgumentException($"Invalid value for {arg}");
                    break;
                case "--bind":
                    if (i + 1 < args.Length)
                        cfg.BindAddress = args[++i];
                    else
                        throw new ArgumentException("Missing value for --bind");
                    break;
                case "--data-dir":
                    if (i + 1 < args.Length)
                        cfg.DataDir = Path.GetFullPath(args[++i]);
                    else
                        throw new ArgumentException("Missing value for --data-dir");
                    break;
                case "--name":
                    if (i + 1 < args.Length)
                        cfg.ServerName = args[++i];
                    break;
                case "--max-rooms":
                    if (TryReadInt(args, ref i, out int maxRooms) && maxRooms >= 1 && maxRooms <= 256)
                        cfg.MaxRooms = maxRooms;
                    else
                        throw new ArgumentException($"Invalid value for {arg}");
                    break;
                case "--turn-seconds":
                    if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ts) && ts >= 1f && ts <= 120f)
                        cfg.TurnDurationSeconds = ts;
                    else
                        throw new ArgumentException("Invalid value for --turn-seconds");
                    break;
                case "--headless":
                    cfg.Headless = true;
                    break;
                case "--no-qr":
                    cfg.DisableQr = true;
                    break;
                case "--no-discovery":
                    cfg.DisableDiscovery = true;
                    break;
                case "--selftest" or "--smoke":
                    cfg.SelfTest = true;
                    cfg.Headless = true;
                    cfg.DisableDiscovery = true;
                    break;
                case "--help" or "-h":
                    PrintUsage();
                    Environment.Exit(0);
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {arg}. Use --help for usage.");
            }
        }
        return cfg;
    }

    public static void PrintUsage()
    {
        Console.WriteLine("""
            Beast Cannon Authoritative PC Local Room Server (.NET 8)

            Usage: BeastCannon.Server [options]
              --port, -p <port>        WebSocket/HTTP listen port (default: 8088)
              --udp-port <port>        UDP LAN discovery port (default: 47777)
              --bind <ip>              Bind address (default: 0.0.0.0)
              --data-dir <path>        Path to SharedData directory
              --name <name>            Server display name for LAN discovery
              --max-rooms <n>          Maximum concurrent rooms (default: 16)
              --turn-seconds <sec>     Turn timer seconds (default: 15)
              --headless               Suppress interactive console banners/QR
              --no-qr                  Disable QR code rendering on startup
              --no-discovery           Disable UDP LAN broadcast discovery
              --selftest, --smoke      Run built-in smoke test and exit
              --help, -h               Show this help
            """);
    }

    public static IReadOnlyList<string> GetLocalIpv4Addresses()
    {
        var results = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                var props = ni.GetIPProperties();
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    if (IPAddress.IsLoopback(ua.Address))
                        continue;
                    string ip = ua.Address.ToString();
                    if (!results.Contains(ip))
                        results.Add(ip);
                }
            }
        }
        catch
        {
            // Ignore restricted interface enumeration environments.
        }

        if (results.Count == 0)
            results.Add("127.0.0.1");

        results.Sort((a, b) => ScoreIp(b).CompareTo(ScoreIp(a)));
        return results;
    }

    private static int ScoreIp(string ip)
    {
        if (ip.StartsWith("192.168.", StringComparison.Ordinal)) return 40;
        if (ip.StartsWith("10.", StringComparison.Ordinal)) return 30;
        if (ip.StartsWith("172.", StringComparison.Ordinal))
        {
            var parts = ip.Split('.');
            if (parts.Length == 4 && int.TryParse(parts[1], out int second) && second is >= 16 and <= 31)
                return 25;
        }
        if (ip.StartsWith("100.", StringComparison.Ordinal)) return 20; // Tailscale CGNAT range
        if (ip == "127.0.0.1") return 0;
        return 10;
    }

    private static bool TryReadInt(string[] args, ref int index, out int value)
    {
        if (index + 1 < args.Length && int.TryParse(args[index + 1], out value))
        {
            index++;
            return true;
        }
        value = 0;
        return false;
    }

    private static string ResolveDefaultDataDir()
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "SharedData"),
            Path.Combine(AppContext.BaseDirectory, "SharedData"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "SharedData"))
        };
        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
                return candidate;
        }
        return candidates[0];
    }
}

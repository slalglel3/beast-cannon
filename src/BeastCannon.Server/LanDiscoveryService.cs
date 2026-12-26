using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace BeastCannon.Server;

/// <summary>
/// Lightweight UDP LAN discovery service.
/// Responds to "BEAST_CANNON_DISCOVER" probes and optionally broadcasts room presence beacons.
/// </summary>
public sealed class LanDiscoveryService : IAsyncDisposable
{
    public const string DiscoverMagic = "BEAST_CANNON_DISCOVER";

    private readonly ServerConfig _config;
    private readonly Func<int> _getRoomCount;
    private readonly Func<int> _getPlayerCount;
    private readonly string _primaryIp;
    private UdpClient? _udp;
    private CancellationTokenSource? _cts;
    private Task? _listenTask;
    private Task? _beaconTask;

    public bool IsRunning => _listenTask is { IsCompleted: false };

    public LanDiscoveryService(
        ServerConfig config,
        string primaryIp,
        Func<int> getRoomCount,
        Func<int> getPlayerCount)
    {
        _config = config;
        _primaryIp = primaryIp;
        _getRoomCount = getRoomCount;
        _getPlayerCount = getPlayerCount;
    }

    public bool TryStart()
    {
        if (_config.DisableDiscovery)
            return false;

        try
        {
            var client = new UdpClient();
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            client.Client.Bind(new IPEndPoint(IPAddress.Any, _config.UdpPort));
            client.EnableBroadcast = true;

            _udp = client;
            _cts = new CancellationTokenSource();
            _listenTask = Task.Run(() => ListenLoopAsync(client, _cts.Token));
            _beaconTask = Task.Run(() => BeaconLoopAsync(client, _cts.Token));
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[LAN Discovery] Failed to bind UDP port {_config.UdpPort}: {ex.Message}");
            _udp?.Dispose();
            _udp = null;
            return false;
        }
    }

    private async Task ListenLoopAsync(UdpClient udp, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var recv = await udp.ReceiveAsync(ct);
                string text = Encoding.UTF8.GetString(recv.Buffer).Trim();
                if (!text.StartsWith(DiscoverMagic, StringComparison.OrdinalIgnoreCase))
                    continue;

                byte[] payload = BuildAnnouncementBytes();
                await udp.SendAsync(payload, payload.Length, recv.RemoteEndPoint);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                // Transient socket error; keep listening until cancelled.
            }
        }
    }

    private async Task BeaconLoopAsync(UdpClient udp, CancellationToken ct)
    {
        var broadcastEndpoint = new IPEndPoint(IPAddress.Broadcast, _config.UdpPort);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(Math.Max(1000, _config.DiscoveryBeaconIntervalMs)));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    byte[] payload = BuildAnnouncementBytes();
                    await udp.SendAsync(payload, payload.Length, broadcastEndpoint);
                }
                catch
                {
                    // Broadcast may be unavailable in isolated virtual networks; probes still work.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private byte[] BuildAnnouncementBytes()
    {
        var packet = new
        {
            type = "BEAST_CANNON_ROOM",
            serverName = _config.ServerName,
            ip = _primaryIp,
            wsPort = _config.Port,
            wsUrl = $"ws://{_primaryIp}:{_config.Port}/ws",
            roomCount = _getRoomCount(),
            playerCount = _getPlayerCount(),
            maxRooms = _config.MaxRooms,
            protocol = 1
        };
        return JsonSerializer.SerializeToUtf8Bytes(packet);
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            try
            {
                _udp?.Close();
                _udp?.Dispose();
            }
            catch { }

            if (_listenTask != null)
            {
                try { await _listenTask; } catch { }
            }
            if (_beaconTask != null)
            {
                try { await _beaconTask; } catch { }
            }

            _cts.Dispose();
            _cts = null;
            _udp = null;
        }
    }
}

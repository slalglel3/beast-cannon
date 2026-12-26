using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using BeastCannon.Core.Match;
using BeastCannon.Core.Protocol;

namespace BeastCannon.Server;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        ServerConfig config;
        try
        {
            config = ServerConfig.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            ServerConfig.PrintUsage();
            return 2;
        }

        if (config.SelfTest)
            return await RunSelfTestAsync(config);

        var ips = ServerConfig.GetLocalIpv4Addresses();
        string primaryIp = ips[0];
        var catalog = new SharedDataCatalog(config.DataDir);
        await using var roomManager = new RoomManager(config, catalog, primaryIp);

        await using var wsHost = new WebSocketHost(
            config,
            roomManager.GetHealthJson,
            roomManager.GetRoomsJson,
            roomManager.OnClientConnectedAsync,
            roomManager.OnMessageAsync,
            roomManager.OnClientDisconnectedAsync);

        wsHost.Start();

        await using var discovery = new LanDiscoveryService(
            config,
            primaryIp,
            () => roomManager.RoomCount,
            () => roomManager.ConnectionCount);
        bool discoveryActive = discovery.TryStart();

        if (!config.Headless)
        {
            PrintStartupBanner(config, ips, primaryIp, catalog, discoveryActive);
        }
        else
        {
            Console.WriteLine($"[BeastCannon.Server] Listening on http://{config.BindAddress}:{wsHost.BoundPort} (ws://{primaryIp}:{wsHost.BoundPort}/ws) | UDP discovery: {(discoveryActive ? config.UdpPort : "disabled")} | Robots: {catalog.Robots.Count} | Maps: {catalog.Maps.Count}");
        }

        using var shutdownCts = new CancellationTokenSource();
        using var sigTermReg = OperatingSystem.IsWindows()
            ? null
            : PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
            {
                ctx.Cancel = true;
                shutdownCts.Cancel();
            });
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            shutdownCts.Cancel();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { shutdownCts.Cancel(); } catch { }
        };

        try
        {
            await Task.Delay(Timeout.Infinite, shutdownCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Clean exit requested.
        }

        Console.WriteLine("[BeastCannon.Server] Shutting down cleanly...");
        return 0;
    }

    private static void PrintStartupBanner(
        ServerConfig config,
        IReadOnlyList<string> ips,
        string primaryIp,
        SharedDataCatalog catalog,
        bool discoveryActive)
    {
        string wsUrl = $"ws://{primaryIp}:{config.Port}/ws";
        Console.WriteLine("============================================================");
        Console.WriteLine("  BEAST CANNON — Authoritative PC Local Room Server (.NET 8)");
        Console.WriteLine("============================================================");
        Console.WriteLine($"  Server Name  : {config.ServerName}");
        Console.WriteLine($"  WebSocket    : {wsUrl}");
        Console.WriteLine($"  Health Check : http://{primaryIp}:{config.Port}/health");
        Console.WriteLine($"  LAN Discovery: {(discoveryActive ? $"UDP :{config.UdpPort} (active)" : "disabled")}");
        Console.WriteLine($"  SharedData   : {catalog.DataDir} ({catalog.Robots.Count} robots, {catalog.Maps.Count} maps)");
        Console.WriteLine($"  Turn Timer   : {config.TurnDurationSeconds:F0}s fixed | Max Rooms: {config.MaxRooms}");
        if (ips.Count > 1)
            Console.WriteLine($"  Other IPs    : {string.Join(", ", ips.Skip(1))}");
        Console.WriteLine("------------------------------------------------------------");

        if (!config.DisableQr)
        {
            try
            {
                Console.WriteLine("  Scan to connect on mobile (same Wi-Fi / Tailscale):");
                Console.WriteLine(QrCodeRenderer.RenderToConsole(wsUrl));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  (QR skipped: {ex.Message})");
            }
        }
        Console.WriteLine("  Press Ctrl+C to stop.");
        Console.WriteLine("============================================================");
    }

    /// <summary>
    /// Built-in end-to-end smoke test: starts server on ephemeral port, checks /health,
    /// connects 8 mock WebSocket clients in a Team2 room, starts match, fires a shot,
    /// disconnects one client, reconnects with token to verify deterministic replay snapshot.
    /// </summary>
    private static async Task<int> RunSelfTestAsync(ServerConfig baseConfig)
    {
        var cfg = new ServerConfig
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            DisableDiscovery = true,
            DisableQr = true,
            Headless = true,
            DataDir = baseConfig.DataDir,
            TurnDurationSeconds = 15f
        };

        var catalog = new SharedDataCatalog(cfg.DataDir);
        await using var roomManager = new RoomManager(cfg, catalog, "127.0.0.1");
        await using var wsHost = new WebSocketHost(
            cfg,
            roomManager.GetHealthJson,
            roomManager.GetRoomsJson,
            roomManager.OnClientConnectedAsync,
            roomManager.OnMessageAsync,
            roomManager.OnClientDisconnectedAsync);

        wsHost.Start();
        int port = wsHost.BoundPort;
        Console.WriteLine($"[SELFTEST] Started on port {port}");

        // 1. Verify /health
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        string health = await http.GetStringAsync($"http://127.0.0.1:{port}/health");
        if (!health.Contains("\"status\":\"ok\"", StringComparison.OrdinalIgnoreCase))
            throw new Exception($"Health check unexpected: {health}");
        Console.WriteLine($"[SELFTEST] /health OK: {health}");

        // 2. Verify QR encoder produces a valid non-empty matrix
        string qr = QrCodeRenderer.RenderToConsole($"ws://127.0.0.1:{port}/ws");
        if (qr.Length < 100) throw new Exception("QR render too short.");
        Console.WriteLine($"[SELFTEST] QR render OK ({qr.Length} chars)");

        // 3. Connect 8 WebSocket clients
        var uri = new Uri($"ws://127.0.0.1:{port}/ws");
        var sockets = new List<ClientWebSocket>();
        var tokens = new List<string>();
        var playerIds = new List<string>();
        string roomId = string.Empty;

        try
        {
            for (int i = 0; i < 8; i++)
            {
                var ws = new ClientWebSocket();
                await ws.ConnectAsync(uri, CancellationToken.None);
                sockets.Add(ws);
                _ = await ReceiveTypeAsync(ws, "welcome");

                if (i == 0)
                {
                    await SendEnvelopeAsync(ws, "create_room", string.Empty, new CreateRoomRequest
                    {
                        RoomName = "SelfTest8",
                        HostName = "Host",
                        RobotId = "lion",
                        MapId = "emerald_cliff",
                        Mode = GameModeType.Team2,
                        MaxPlayers = 8,
                        TurnDurationSec = 15f
                    });
                }
                else
                {
                    string[] species = ["lion", "giraffe", "elephant", "turtle", "chameleon", "leopard", "wolf", "shark"];
                    await SendEnvelopeAsync(ws, "join_room", roomId, new JoinRoomRequest
                    {
                        RoomId = roomId,
                        PlayerName = $"P{i + 1}",
                        RobotId = species[i],
                        PreferredTeamId = i % 2
                    });
                }

                var joined = await ReceiveTypeAsync(sockets[i], "joined_room");
                using var doc = JsonDocument.Parse(joined.PayloadJson);
                roomId = doc.RootElement.GetProperty("roomId").GetString() ?? roomId;
                playerIds.Add(doc.RootElement.GetProperty("playerId").GetString() ?? string.Empty);
                tokens.Add(doc.RootElement.GetProperty("reconnectToken").GetString() ?? string.Empty);
            }
            Console.WriteLine($"[SELFTEST] 8 clients joined room {roomId}");

            // 4. Start match
            await SendEnvelopeAsync(sockets[0], "start_match", roomId, new { autoFillAi = false });
            var startEnv = await ReceiveTypeAsync(sockets[0], "match_started");
            using var startDoc = JsonDocument.Parse(startEnv.PayloadJson);
            int mapSeed = startDoc.RootElement.GetProperty("mapSeed").GetInt32();
            string activeId = startDoc.RootElement.GetProperty("turn").GetProperty("activePlayerId").GetString() ?? string.Empty;
            int activeIdx = playerIds.IndexOf(activeId);
            if (activeIdx < 0) throw new Exception($"Active player {activeId} not found.");
            Console.WriteLine($"[SELFTEST] Match started (seed={mapSeed}, active={activeId})");

            // 5. Active player moves & fires
            await SendEnvelopeAsync(sockets[activeIdx], "command", roomId, new PlayerCommandDto
            {
                CommandType = "move",
                Direction = 1f,
                DistancePx = 24f
            });
            await SendEnvelopeAsync(sockets[activeIdx], "command", roomId, new PlayerCommandDto
            {
                CommandType = "fire",
                AimAngleDeg = 42f,
                Direction = 1f,
                PowerRatio = 0.72f,
                WeaponSlot = BeastCannon.Core.Entities.Robots.WeaponSlotType.Basic
            });

            // 6. Test reconnect token replay
            var reconnectWs = new ClientWebSocket();
            sockets.Add(reconnectWs);
            await sockets[1].CloseAsync(WebSocketCloseStatus.NormalClosure, "drop", CancellationToken.None);
            await Task.Delay(150);

            await reconnectWs.ConnectAsync(uri, CancellationToken.None);
            _ = await ReceiveTypeAsync(reconnectWs, "welcome");
            await SendEnvelopeAsync(reconnectWs, "reconnect", roomId, new JoinRoomRequest
            {
                RoomId = roomId,
                ReconnectToken = tokens[1]
            });

            var snapEnv = await ReceiveTypeAsync(reconnectWs, "reconnect_snapshot");
            var snap = JsonSerializer.Deserialize<ReconnectSnapshotDto>(snapEnv.PayloadJson, SharedDataCatalog.JsonOptions);
            if (snap == null || snap.MapSeed != mapSeed || snap.Entities.Count < 8)
                throw new Exception("Reconnect snapshot mismatch.");
            Console.WriteLine($"[SELFTEST] Reconnect replay OK (seed={snap.MapSeed}, explosions={snap.Explosions.Count}, entities={snap.Entities.Count}, hash={snap.TerrainHashHex})");

            // 7. Test ping/emote relay
            await SendEnvelopeAsync(sockets[0], "ping_emote", roomId, new PingEmoteDto
            {
                Kind = "emote",
                Code = "roar",
                X = 100f,
                Y = 200f
            });
            _ = await ReceiveTypeAsync(sockets[0], "ping_emote");
            Console.WriteLine("[SELFTEST] Ping/emote relay OK");

            Console.WriteLine("[SELFTEST] PASSED ALL CHECKS");
            return 0;
        }
        finally
        {
            foreach (var ws in sockets)
            {
                try
                {
                    if (ws.State == WebSocketState.Open)
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                }
                catch { }
                ws.Dispose();
            }
        }
    }

    private static async Task SendEnvelopeAsync<T>(ClientWebSocket ws, string type, string roomId, T payload)
    {
        var env = new WireEnvelope
        {
            Type = type,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            RoomId = roomId,
            PayloadJson = JsonSerializer.Serialize(payload, SharedDataCatalog.JsonOptions)
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(env, SharedDataCatalog.JsonOptions);
        await ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
    }

    private static async Task<WireEnvelope> ReceiveTypeAsync(ClientWebSocket ws, string expectedType)
    {
        var buf = new byte[16 * 1024];
        using var ms = new MemoryStream();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        while (!cts.IsCancellationRequested)
        {
            ms.SetLength(0);
            WebSocketReceiveResult res;
            do
            {
                res = await ws.ReceiveAsync(buf, cts.Token);
                if (res.MessageType == WebSocketMessageType.Close)
                    throw new Exception($"Socket closed waiting for {expectedType}");
                ms.Write(buf, 0, res.Count);
            }
            while (!res.EndOfMessage);

            string text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            var env = JsonSerializer.Deserialize<WireEnvelope>(text, SharedDataCatalog.JsonOptions);
            if (env != null && string.Equals(env.Type, expectedType, StringComparison.OrdinalIgnoreCase))
                return env;
            if (env != null && string.Equals(env.Type, "error", StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Server error while waiting for {expectedType}: {env.PayloadJson}");
        }
        throw new TimeoutException($"Timed out waiting for {expectedType}");
    }
}

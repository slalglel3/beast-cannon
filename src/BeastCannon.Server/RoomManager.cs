using System.Collections.Concurrent;
using System.Text.Json;
using BeastCannon.Core.Match;
using BeastCannon.Core.Protocol;

namespace BeastCannon.Server;

/// <summary>
/// Manages concurrent rooms, connection lifecycle, and JSON wire envelope routing.
/// </summary>
public sealed class RoomManager : IAsyncDisposable
{
    private readonly ServerConfig _config;
    private readonly SharedDataCatalog _catalog;
    private readonly string _primaryIp;
    private readonly ConcurrentDictionary<string, GameRoom> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ClientConnection> _connections = new(StringComparer.Ordinal);
    private readonly DateTime _startedUtc = DateTime.UtcNow;

    public int RoomCount => _rooms.Count;
    public int ConnectionCount => _connections.Count;

    public RoomManager(ServerConfig config, SharedDataCatalog catalog, string primaryIp)
    {
        _config = config;
        _catalog = catalog;
        _primaryIp = primaryIp;
    }

    public string GetHealthJson()
    {
        long memBytes = GC.GetTotalMemory(forceFullCollection: false);
        var payload = new
        {
            status = "ok",
            server = "BeastCannon.Server",
            serverName = _config.ServerName,
            uptimeSec = Math.Round((DateTime.UtcNow - _startedUtc).TotalSeconds, 1),
            rooms = _rooms.Count,
            maxRooms = _config.MaxRooms,
            connections = _connections.Count,
            memoryMb = Math.Round(memBytes / (1024.0 * 1024.0), 2),
            robotsLoaded = _catalog.Robots.Count,
            mapsLoaded = _catalog.Maps.Count
        };
        return JsonSerializer.Serialize(payload, SharedDataCatalog.JsonOptions);
    }

    public string GetRoomsJson()
    {
        var summaries = _rooms.Values
            .Select(r => r.GetSummary(_primaryIp, _config.Port))
            .OrderBy(s => s.RoomId, StringComparer.Ordinal)
            .ToList();
        return JsonSerializer.Serialize(summaries, SharedDataCatalog.JsonOptions);
    }

    public Task OnClientConnectedAsync(ClientConnection conn, CancellationToken ct)
    {
        _connections[conn.ConnectionId] = conn;
        return SendEnvelopeAsync(conn, "welcome", string.Empty, new
        {
            connectionId = conn.ConnectionId,
            serverName = _config.ServerName,
            protocol = 1,
            maps = _catalog.Maps.Keys.OrderBy(k => k).ToArray(),
            robots = _catalog.Robots.Keys.OrderBy(k => k).ToArray(),
            rooms = _rooms.Values.Select(r => r.GetSummary(_primaryIp, _config.Port)).ToList()
        });
    }

    public async Task OnClientDisconnectedAsync(ClientConnection conn)
    {
        _connections.TryRemove(conn.ConnectionId, out _);
        if (!string.IsNullOrEmpty(conn.RoomId) && !string.IsNullOrEmpty(conn.PlayerId))
        {
            if (_rooms.TryGetValue(conn.RoomId, out var room))
            {
                await room.MarkDisconnectedAsync(conn.PlayerId);
                if (room.Phase == MatchPhase.Lobby && room.ConnectedHumanCount == 0 && _rooms.TryRemove(conn.RoomId, out var empty))
                {
                    await empty.DisposeAsync();
                }
            }
        }
    }

    public async Task OnMessageAsync(ClientConnection conn, string rawJson, CancellationToken ct)
    {
        WireEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<WireEnvelope>(rawJson, SharedDataCatalog.JsonOptions);
        }
        catch (Exception ex)
        {
            await SendErrorAsync(conn, conn.RoomId ?? string.Empty, $"invalid_json: {ex.Message}");
            return;
        }

        if (envelope == null || string.IsNullOrWhiteSpace(envelope.Type))
        {
            await SendErrorAsync(conn, conn.RoomId ?? string.Empty, "missing_envelope_type");
            return;
        }

        string type = envelope.Type.Trim().ToLowerInvariant();
        string payloadJson = string.IsNullOrWhiteSpace(envelope.PayloadJson) ? "{}" : envelope.PayloadJson;

        try
        {
            switch (type)
            {
                case "ping":
                    await SendEnvelopeAsync(conn, "pong", conn.RoomId ?? string.Empty, new { ok = true });
                    break;

                case "list_rooms":
                {
                    var list = _rooms.Values.Select(r => r.GetSummary(_primaryIp, _config.Port)).ToList();
                    await SendEnvelopeAsync(conn, "rooms_list", string.Empty, list);
                    break;
                }

                case "create_room":
                {
                    if (_rooms.Count >= _config.MaxRooms)
                    {
                        await SendErrorAsync(conn, string.Empty, "max_rooms_reached");
                        break;
                    }

                    var req = JsonSerializer.Deserialize<CreateRoomRequest>(payloadJson, SharedDataCatalog.JsonOptions) ?? new CreateRoomRequest();
                    if (req.TurnDurationSec <= 0f) req.TurnDurationSec = _config.TurnDurationSeconds;

                    string roomId = GenerateRoomCode();
                    var room = new GameRoom(roomId, req, _catalog);
                    _rooms[roomId] = room;

                    var joinReq = new JoinRoomRequest
                    {
                        RoomId = roomId,
                        PlayerName = req.HostName,
                        RobotId = req.RobotId,
                        PreferredTeamId = 0
                    };
                    var (ok, err, _) = await room.AddOrReconnectPlayerAsync(conn, joinReq, isHost: true);
                    if (!ok)
                    {
                        _rooms.TryRemove(roomId, out _);
                        await room.DisposeAsync();
                        await SendErrorAsync(conn, roomId, err);
                    }
                    break;
                }

                case "join_room":
                case "reconnect":
                {
                    var req = JsonSerializer.Deserialize<JoinRoomRequest>(payloadJson, SharedDataCatalog.JsonOptions) ?? new JoinRoomRequest();
                    string roomId = !string.IsNullOrWhiteSpace(req.RoomId) ? req.RoomId : envelope.RoomId;
                    if (string.IsNullOrWhiteSpace(roomId) || !_rooms.TryGetValue(roomId.Trim(), out var room))
                    {
                        await SendErrorAsync(conn, roomId ?? string.Empty, "room_not_found");
                        break;
                    }

                    var (ok, err, _) = await room.AddOrReconnectPlayerAsync(conn, req);
                    if (!ok)
                        await SendErrorAsync(conn, room.RoomId, err);
                    break;
                }

                case "leave_room":
                {
                    if (!TryGetClientRoom(conn, out var room, out var playerId)) break;
                    await room.RemoveSlotAsync(playerId);
                    conn.RoomId = null;
                    conn.PlayerId = null;
                    await SendEnvelopeAsync(conn, "left_room", room.RoomId, new { ok = true });
                    if (room.Phase == MatchPhase.Lobby && room.ConnectedHumanCount == 0 && _rooms.TryRemove(room.RoomId, out var empty))
                        await empty.DisposeAsync();
                    break;
                }

                case "ready":
                {
                    if (!TryGetClientRoom(conn, out var room, out var playerId)) break;
                    var dto = JsonSerializer.Deserialize<ReadyPayload>(payloadJson, SharedDataCatalog.JsonOptions) ?? new ReadyPayload();
                    await room.UpdateLobbySlotAsync(playerId, dto.IsReady, dto.RobotId, dto.TeamId);
                    break;
                }

                case "add_ai":
                {
                    if (!TryGetClientRoom(conn, out var room, out _)) break;
                    var dto = JsonSerializer.Deserialize<AddAiPayload>(payloadJson, SharedDataCatalog.JsonOptions) ?? new AddAiPayload();
                    var (ok, err) = await room.AddAiSlotAsync(dto.RobotId, dto.TeamId, dto.Difficulty, dto.Name);
                    if (!ok) await SendErrorAsync(conn, room.RoomId, err);
                    break;
                }

                case "remove_ai":
                {
                    if (!TryGetClientRoom(conn, out var room, out _)) break;
                    var dto = JsonSerializer.Deserialize<RemoveSlotPayload>(payloadJson, SharedDataCatalog.JsonOptions);
                    if (dto != null && !string.IsNullOrWhiteSpace(dto.PlayerId))
                        await room.RemoveSlotAsync(dto.PlayerId);
                    break;
                }

                case "room_settings":
                {
                    if (!TryGetClientRoom(conn, out var room, out _)) break;
                    var dto = JsonSerializer.Deserialize<RoomSettingsPayload>(payloadJson, SharedDataCatalog.JsonOptions);
                    if (dto != null)
                        await room.UpdateRoomSettingsAsync(dto.MapId, dto.Mode, dto.MapSeed);
                    break;
                }

                case "start_match":
                {
                    if (!TryGetClientRoom(conn, out var room, out _)) break;
                    var dto = JsonSerializer.Deserialize<StartMatchPayload>(payloadJson, SharedDataCatalog.JsonOptions) ?? new StartMatchPayload();
                    var (ok, err) = await room.StartMatchAsync(dto.AutoFillAi, dto.AiDifficulty);
                    if (!ok) await SendErrorAsync(conn, room.RoomId, err);
                    break;
                }

                case "command":
                {
                    if (!TryGetClientRoom(conn, out var room, out var playerId)) break;
                    var cmd = JsonSerializer.Deserialize<PlayerCommandDto>(payloadJson, SharedDataCatalog.JsonOptions);
                    if (cmd == null)
                    {
                        await SendErrorAsync(conn, room.RoomId, "invalid_command");
                        break;
                    }
                    cmd.PlayerId = playerId;
                    var (ok, err) = await room.HandleCommandAsync(playerId, cmd);
                    if (!ok) await SendErrorAsync(conn, room.RoomId, err);
                    break;
                }

                case "ping_emote":
                case "emote":
                {
                    if (!TryGetClientRoom(conn, out var room, out var playerId)) break;
                    var pe = JsonSerializer.Deserialize<PingEmoteDto>(payloadJson, SharedDataCatalog.JsonOptions) ?? new PingEmoteDto();
                    await room.RelayPingEmoteAsync(playerId, pe);
                    break;
                }

                case "request_snapshot":
                {
                    if (!TryGetClientRoom(conn, out var room, out var playerId)) break;
                    await room.SendReconnectSnapshotAsync(playerId);
                    break;
                }

                default:
                    await SendErrorAsync(conn, conn.RoomId ?? string.Empty, $"unknown_message_type: {type}");
                    break;
            }
        }
        catch (Exception ex)
        {
            await SendErrorAsync(conn, conn.RoomId ?? string.Empty, $"handler_error: {ex.Message}");
        }
    }

    private bool TryGetClientRoom(ClientConnection conn, out GameRoom room, out string playerId)
    {
        if (!string.IsNullOrEmpty(conn.RoomId) &&
            !string.IsNullOrEmpty(conn.PlayerId) &&
            _rooms.TryGetValue(conn.RoomId, out var found))
        {
            room = found;
            playerId = conn.PlayerId;
            return true;
        }
        room = null!;
        playerId = string.Empty;
        return false;
    }

    private string GenerateRoomCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> code = stackalloc char[5];
        for (int attempt = 0; attempt < 32; attempt++)
        {
            for (int i = 0; i < code.Length; i++)
                code[i] = chars[Random.Shared.Next(chars.Length)];
            string id = new(code);
            if (!_rooms.ContainsKey(id))
                return id;
        }
        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    private static Task SendEnvelopeAsync<T>(ClientConnection conn, string type, string roomId, T payload)
    {
        var env = new WireEnvelope
        {
            Type = type,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            RoomId = roomId,
            PayloadJson = JsonSerializer.Serialize(payload, SharedDataCatalog.JsonOptions)
        };
        return conn.SendTextAsync(JsonSerializer.SerializeToUtf8Bytes(env, SharedDataCatalog.JsonOptions));
    }

    private static Task SendErrorAsync(ClientConnection conn, string roomId, string error) =>
        SendEnvelopeAsync(conn, "error", roomId, new { message = error });

    public async ValueTask DisposeAsync()
    {
        foreach (var room in _rooms.Values)
            await room.DisposeAsync();
        _rooms.Clear();
        _connections.Clear();
    }

    private sealed class ReadyPayload
    {
        public bool? IsReady { get; set; }
        public string? RobotId { get; set; }
        public int? TeamId { get; set; }
    }

    private sealed class AddAiPayload
    {
        public string? RobotId { get; set; }
        public int TeamId { get; set; } = -1;
        public AiDifficulty Difficulty { get; set; } = AiDifficulty.Normal;
        public string? Name { get; set; }
    }

    private sealed class RemoveSlotPayload
    {
        public string? PlayerId { get; set; }
    }

    private sealed class RoomSettingsPayload
    {
        public string? MapId { get; set; }
        public GameModeType? Mode { get; set; }
        public int? MapSeed { get; set; }
    }

    private sealed class StartMatchPayload
    {
        public bool AutoFillAi { get; set; }
        public AiDifficulty AiDifficulty { get; set; } = AiDifficulty.Normal;
    }
}

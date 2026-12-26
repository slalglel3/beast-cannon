using System.Text.Json;
using BeastCannon.Core.AI;
using BeastCannon.Core.Entities.Projectiles;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Entities.Summons;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Match;
using BeastCannon.Core.Math;
using BeastCannon.Core.Protocol;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;

namespace BeastCannon.Server;

/// <summary>
/// Authoritative simulation room hosting 2..8 players (human + TacticalAI).
/// Synchronizes terrain via mapSeed + cumulative ExplosionEvent[] only (never bitmaps).
/// </summary>
public sealed class GameRoom : IAsyncDisposable
{
    public string RoomId { get; }
    public string RoomName { get; set; }
    public string MapId { get; set; }
    public int MapSeed { get; private set; }
    public GameModeType Mode { get; set; }
    public int MaxPlayers { get; set; }
    public float TurnDurationSec { get; set; }
    public string HostPlayerId { get; private set; } = string.Empty;

    private readonly SharedDataCatalog _catalog;
    private readonly Func<string, RobotDefinition, Vec2f, int, string, AnimalRobot> _robotFactory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<PlayerSlot> _players = new();
    private readonly Dictionary<string, ClientConnection> _connections = new();
    private readonly List<ExplosionLogEntryDto> _explosionLog = new();
    private readonly List<WorldEventDto> _pendingEvents = new();
    private readonly TacticalAI _ai = new();

    private MatchState? _match;
    private MapDefinition? _activeMap;
    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private int _aiCounter;
    private int _playerCounter;
    private bool _aiTurnScheduled;
    private float _aiThinkTimerSec;
    private float _lastBroadcastTimeSec;
    private int _disposed;

    public MatchPhase Phase => _match?.Phase ?? MatchPhase.Lobby;
    public int PlayerCount => _players.Count;
    public int ConnectedHumanCount
    {
        get
        {
            int count = 0;
            foreach (var p in _players)
                if (!p.IsAi && p.IsConnected) count++;
            return count;
        }
    }

    public GameRoom(
        string roomId,
        CreateRoomRequest request,
        SharedDataCatalog catalog,
        Func<string, RobotDefinition, Vec2f, int, string, AnimalRobot>? robotFactory = null)
    {
        RoomId = roomId;
        RoomName = string.IsNullOrWhiteSpace(request.RoomName) ? $"Room {roomId}" : request.RoomName.Trim();
        MapId = string.IsNullOrWhiteSpace(request.MapId) ? "emerald_cliff" : request.MapId.Trim();
        Mode = request.Mode;
        MaxPlayers = Math.Clamp(request.MaxPlayers, 2, TurnScheduler.MaxPlayersLimit);
        TurnDurationSec = request.TurnDurationSec >= 1f ? Math.Clamp(request.TurnDurationSec, 1f, 120f) : 15f;
        MapSeed = Random.Shared.Next(1, int.MaxValue);
        _catalog = catalog;
        _robotFactory = robotFactory ?? RobotFactory.Create;
    }

    public RoomSummaryDto GetSummary(string hostAddress, int port) => new()
    {
        RoomId = RoomId,
        RoomName = RoomName,
        MapId = MapId,
        Mode = Mode,
        PlayerCount = _players.Count,
        MaxPlayers = MaxPlayers,
        Phase = Phase,
        HostAddress = hostAddress,
        Port = port
    };

    public async Task<(bool Ok, string Error, PlayerSlot? Slot)> AddOrReconnectPlayerAsync(
        ClientConnection conn,
        JoinRoomRequest request,
        bool isHost = false)
    {
        await _gate.WaitAsync();
        try
        {
            // Reconnect check via token
            if (!string.IsNullOrWhiteSpace(request.ReconnectToken))
            {
                var existing = _players.FirstOrDefault(p =>
                    !string.IsNullOrEmpty(p.ReconnectToken) &&
                    string.Equals(p.ReconnectToken, request.ReconnectToken, StringComparison.Ordinal));
                if (existing != null)
                {
                    existing.IsConnected = true;
                    existing.ConsecutiveTimeouts = 0;
                    _connections[existing.PlayerId] = conn;
                    conn.RoomId = RoomId;
                    conn.PlayerId = existing.PlayerId;
                    conn.ReconnectToken = existing.ReconnectToken;

                    await SendToAsync(conn, "reconnect_snapshot", BuildReconnectSnapshotLocked(existing.PlayerId));
                    await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
                    return (true, string.Empty, existing);
                }
            }

            if (Phase != MatchPhase.Lobby)
                return (false, "Match already started. Provide a valid reconnectToken to rejoin.", null);

            if (_players.Count >= MaxPlayers)
                return (false, "Room is full.", null);

            _playerCounter++;
            string playerId = $"p{_playerCounter}";
            string token = Guid.NewGuid().ToString("N");
            var def = _catalog.GetRobotDefinition(request.RobotId);
            int teamId = ResolveTeamIdLocked(request.PreferredTeamId, _players.Count);

            var slot = new PlayerSlot
            {
                PlayerId = playerId,
                DisplayName = string.IsNullOrWhiteSpace(request.PlayerName) ? $"Pilot {_playerCounter}" : request.PlayerName.Trim(),
                RobotId = def.Id,
                TeamId = teamId,
                IsAi = false,
                IsReady = isHost,
                IsConnected = true,
                ReconnectToken = token
            };

            _players.Add(slot);
            _connections[playerId] = conn;
            if (isHost || string.IsNullOrEmpty(HostPlayerId))
                HostPlayerId = playerId;

            conn.RoomId = RoomId;
            conn.PlayerId = playerId;
            conn.ReconnectToken = token;

            await SendToAsync(conn, "joined_room", new
            {
                roomId = RoomId,
                playerId = slot.PlayerId,
                teamId = slot.TeamId,
                robotId = slot.RobotId,
                reconnectToken = slot.ReconnectToken,
                isHost = HostPlayerId == slot.PlayerId,
                lobby = BuildLobbySnapshotLocked()
            });
            await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
            return (true, string.Empty, slot);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(bool Ok, string Error)> AddAiSlotAsync(string? robotId, int preferredTeamId, AiDifficulty difficulty, string? name = null)
    {
        await _gate.WaitAsync();
        try
        {
            if (Phase != MatchPhase.Lobby)
                return (false, "Cannot add AI after match start.");
            if (_players.Count >= MaxPlayers)
                return (false, "Room is full.");

            _aiCounter++;
            string aiId = $"ai{_aiCounter}";
            string chosenRobot = !string.IsNullOrWhiteSpace(robotId)
                ? _catalog.GetRobotDefinition(robotId).Id
                : PickDefaultRobotForIndex(_players.Count);

            var slot = new PlayerSlot
            {
                PlayerId = aiId,
                DisplayName = string.IsNullOrWhiteSpace(name) ? $"Bot-{difficulty}-{_aiCounter}" : name.Trim(),
                RobotId = chosenRobot,
                TeamId = ResolveTeamIdLocked(preferredTeamId, _players.Count),
                IsAi = true,
                AiDifficulty = difficulty,
                IsReady = true,
                IsConnected = true,
                ReconnectToken = string.Empty
            };

            _players.Add(slot);
            await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
            return (true, string.Empty);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> RemoveSlotAsync(string targetPlayerId)
    {
        await _gate.WaitAsync();
        try
        {
            int idx = _players.FindIndex(p => p.PlayerId == targetPlayerId);
            if (idx < 0) return false;
            var removed = _players[idx];
            _connections.Remove(targetPlayerId);

            if (Phase == MatchPhase.Lobby)
            {
                _players.RemoveAt(idx);
                if (HostPlayerId == targetPlayerId)
                    HostPlayerId = _players.FirstOrDefault(p => !p.IsAi)?.PlayerId ?? string.Empty;
                await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
            }
            else
            {
                removed.IsConnected = false;
                await BroadcastLocked("player_disconnected", new { playerId = targetPlayerId });
            }
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task MarkDisconnectedAsync(string playerId)
    {
        await _gate.WaitAsync();
        try
        {
            _connections.Remove(playerId);
            var slot = _players.FirstOrDefault(p => p.PlayerId == playerId);
            if (slot == null) return;

            slot.IsConnected = false;
            if (Phase == MatchPhase.Lobby)
            {
                _players.Remove(slot);
                if (HostPlayerId == playerId)
                    HostPlayerId = _players.FirstOrDefault(p => !p.IsAi)?.PlayerId ?? string.Empty;
                await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
            }
            else
            {
                await BroadcastLocked("player_disconnected", new { playerId });
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateLobbySlotAsync(string playerId, bool? ready, string? robotId, int? teamId)
    {
        await _gate.WaitAsync();
        try
        {
            if (Phase != MatchPhase.Lobby) return;
            var slot = _players.FirstOrDefault(p => p.PlayerId == playerId);
            if (slot == null) return;

            if (ready.HasValue) slot.IsReady = ready.Value;
            if (!string.IsNullOrWhiteSpace(robotId)) slot.RobotId = _catalog.GetRobotDefinition(robotId).Id;
            if (teamId.HasValue && teamId.Value >= 0 && teamId.Value <= 7) slot.TeamId = teamId.Value;

            await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateRoomSettingsAsync(string? mapId, GameModeType? mode, int? seed)
    {
        await _gate.WaitAsync();
        try
        {
            if (Phase != MatchPhase.Lobby) return;
            if (!string.IsNullOrWhiteSpace(mapId)) MapId = _catalog.GetMapDefinition(mapId).MapId;
            if (mode.HasValue) Mode = mode.Value;
            if (seed.HasValue) MapSeed = seed.Value;
            await BroadcastLocked("lobby_snapshot", BuildLobbySnapshotLocked());
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(bool Ok, string Error)> StartMatchAsync(bool autoFillAi = false, AiDifficulty fillDifficulty = AiDifficulty.Normal)
    {
        await _gate.WaitAsync();
        try
        {
            if (Phase != MatchPhase.Lobby)
                return (false, "Match already started.");

            if (autoFillAi && _players.Count < 2)
            {
                while (_players.Count < 2)
                {
                    _aiCounter++;
                    _players.Add(new PlayerSlot
                    {
                        PlayerId = $"ai{_aiCounter}",
                        DisplayName = $"Bot-{fillDifficulty}-{_aiCounter}",
                        RobotId = PickDefaultRobotForIndex(_players.Count),
                        TeamId = ResolveTeamIdLocked(-1, _players.Count),
                        IsAi = true,
                        AiDifficulty = fillDifficulty,
                        IsReady = true,
                        IsConnected = true
                    });
                }
            }

            if (_players.Count < 2)
                return (false, "At least 2 players (or AI bots) are required to start.");

            var map = _catalog.GetMapDefinition(MapId);
            _activeMap = map;
            _explosionLog.Clear();
            _pendingEvents.Clear();

            var terrain = ChunkedTerrain.GenerateProcedural(map.ToTerrainConfig(MapSeed));
            var water = new WaterField(map.Width, map.BaseWaterLevelY, map.TideAmplitude);
            foreach (var wb in map.WaterBodies)
                water.AddWaterBody(wb.MinX, wb.MaxX, wb.SurfaceY);

            var rng = new DeterministicRng(MapSeed);
            var weather = new WeatherCycle();
            var world = new WorldContext(terrain, water, rng, weather);
            world.EventDispatched += OnWorldEventDispatched;

            // Populate natural props
            foreach (var b in map.Boulders)
                world.AddEntity(new RollingBoulder(b.Id, new Vec2f(b.X, b.Y), b.Radius));
            foreach (var t in map.Trees)
                world.AddEntity(new TreeObject(t.Id, new Vec2f(t.X, t.Y), 24f, t.TrunkHeight));
            foreach (var bush in map.Bushes)
                world.AddEntity(new BushObject(bush.Id, new Vec2f(bush.X, bush.Y), bush.Radius));

            // Spawn robots at map spawn points
            for (int i = 0; i < _players.Count; i++)
            {
                var p = _players[i];
                var def = _catalog.GetRobotDefinition(p.RobotId);
                Vec2f spawnPos = ResolveSpawnPosition(map, i, def.Radius, terrain);
                var robot = _robotFactory(p.PlayerId, def, spawnPos, p.TeamId, p.DisplayName);
                robot.IsAiControlled = p.IsAi;
                world.AddEntity(robot);
            }

            world.PumpEvents();
            _pendingEvents.Clear();

            var matchConfig = new MatchConfig
            {
                Mode = Mode,
                MapId = map.MapId,
                MapSeed = MapSeed,
                TurnDurationSec = TurnDurationSec,
                MaxPlayers = MaxPlayers,
                Players = _players.ToList()
            };

            _match = new MatchState(matchConfig, world);
            _match.StartMatch();
            ScheduleAiIfActiveLocked();
            _lastBroadcastTimeSec = _match.Scheduler.RemainingTimeSec;

            await BroadcastLocked("match_started", BuildMatchStartSnapshotLocked());
            await FlushEventsLocked();

            _loopCts = new CancellationTokenSource();
            _loopTask = Task.Run(() => RunMatchLoopAsync(_loopCts.Token));
            return (true, string.Empty);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SendReconnectSnapshotAsync(string playerId)
    {
        await _gate.WaitAsync();
        try
        {
            if (_connections.TryGetValue(playerId, out var conn))
                await SendToAsync(conn, "reconnect_snapshot", BuildReconnectSnapshotLocked(playerId));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(bool Ok, string Error)> HandleCommandAsync(string senderId, PlayerCommandDto cmd)
    {
        await _gate.WaitAsync();
        try
        {
            if (_match == null || _match.Phase != MatchPhase.Active)
                return (false, "Match is not active.");

            var active = _match.Scheduler.ActivePlayer;
            if (active == null || !string.Equals(active.PlayerId, senderId, StringComparison.Ordinal))
                return (false, "Not your turn.");

            var robot = _match.World.FindEntity(senderId) as AnimalRobot;
            if (robot == null || !robot.IsAlive)
                return (false, "Robot is not alive.");

            _match.Scheduler.RecordPlayerAction();
            string type = (cmd.CommandType ?? string.Empty).Trim().ToLowerInvariant();
            bool endTurnAfter = false;

            switch (type)
            {
                case "move":
                {
                    float dir = Math.Clamp(cmd.Direction, -1f, 1f);
                    float dist = Math.Clamp(cmd.DistancePx, 0f, 180f);
                    robot.Move(dir, dist, _match.World);
                    _match.World.PumpEvents();
                    break;
                }
                case "aim":
                {
                    float angle = float.IsFinite(cmd.AimAngleDeg) ? cmd.AimAngleDeg : robot.AimAngleDeg;
                    float? facing = MathF.Abs(cmd.Direction) > 0.01f ? cmd.Direction : null;
                    robot.Aim(angle, facing);
                    break;
                }
                case "fire":
                {
                    float angle = float.IsFinite(cmd.AimAngleDeg) ? cmd.AimAngleDeg : robot.AimAngleDeg;
                    float? facing = MathF.Abs(cmd.Direction) > 0.01f ? cmd.Direction : null;
                    robot.Aim(angle, facing);
                    float power = float.IsFinite(cmd.PowerRatio) ? Math.Clamp(cmd.PowerRatio, 0.08f, 1.0f) : 0.6f;
                    var fired = robot.FireWeapon(cmd.WeaponSlot, power, _match.World);
                    if (fired.Count == 0)
                        return (false, "Weapon unavailable (cooldown or gauge).");
                    _match.World.PumpEvents();
                    StepPhysicsUntilSettledLocked(maxSeconds: 5.0f);
                    endTurnAfter = true;
                    break;
                }
                case "item":
                {
                    Vec2f? target = (float.IsFinite(cmd.TargetX) && float.IsFinite(cmd.TargetY) && (cmd.TargetX != 0f || cmd.TargetY != 0f))
                        ? new Vec2f(cmd.TargetX, cmd.TargetY)
                        : null;
                    bool used = robot.UseItem(cmd.ItemType, _match.World, target);
                    if (!used)
                        return (false, "Item unavailable or missing target.");
                    _match.World.PumpEvents();
                    break;
                }
                case "context":
                {
                    Vec2f? dir = (MathF.Abs(cmd.Direction) > 0.01f || MathF.Abs(cmd.AimAngleDeg) > 0.01f)
                        ? new Vec2f(cmd.Direction, -MathF.Sin(cmd.AimAngleDeg * MathF.PI / 180f))
                        : null;
                    robot.TriggerContextAction(_match.World, dir);
                    _match.World.PumpEvents();
                    StepPhysicsUntilSettledLocked(maxSeconds: 2.0f);
                    break;
                }
                case "end_turn":
                {
                    endTurnAfter = true;
                    break;
                }
                default:
                    return (false, $"Unknown commandType: {cmd.CommandType}");
            }

            await FlushEventsLocked();
            await BroadcastSnapshotDeltaLocked();

            if (endTurnAfter)
            {
                await AdvanceTurnLocked();
            }

            return (true, string.Empty);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RelayPingEmoteAsync(string senderId, PingEmoteDto msg)
    {
        await _gate.WaitAsync();
        try
        {
            var sender = _players.FirstOrDefault(p => p.PlayerId == senderId);
            if (sender == null) return;

            msg.SenderId = senderId;
            msg.TeamId = sender.TeamId;
            msg.Kind = string.IsNullOrWhiteSpace(msg.Kind) ? "ping" : msg.Kind.ToLowerInvariant();

            bool teamOnly = msg.Kind == "ping" && Mode != GameModeType.FreeForAll;
            byte[] packet = EncodeEnvelope("ping_emote", msg);

            foreach (var p in _players)
            {
                if (teamOnly && p.TeamId != sender.TeamId) continue;
                if (_connections.TryGetValue(p.PlayerId, out var conn))
                    await conn.SendTextAsync(packet);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RunMatchLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        const float tickDt = 0.25f;

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                await _gate.WaitAsync(ct);
                try
                {
                    if (_match == null || _match.Phase != MatchPhase.Active)
                        break;

                    // Keep idle physics/motions/roars/water alive softly
                    _match.World.Step(tickDt);
                    await FlushEventsLocked();

                    // AI turn execution after short think delay
                    if (_aiTurnScheduled)
                    {
                        _aiThinkTimerSec -= tickDt;
                        if (_aiThinkTimerSec <= 0f)
                        {
                            _aiTurnScheduled = false;
                            await ExecuteAiTurnLocked();
                            continue;
                        }
                    }

                    bool expired = _match.Scheduler.TickTimer(tickDt, out bool delegatedToAi);
                    if (delegatedToAi && _match.Scheduler.ActivePlayer != null)
                    {
                        var p = _match.Scheduler.ActivePlayer;
                        if (_match.World.FindEntity(p.PlayerId) is AnimalRobot r)
                            r.IsAiControlled = true;
                        await BroadcastLocked("ai_delegated", new { playerId = p.PlayerId, turnNumber = _match.Scheduler.TurnNumber });
                    }

                    if (expired)
                    {
                        await BroadcastLocked("turn_timeout", new
                        {
                            playerId = _match.Scheduler.ActivePlayer?.PlayerId ?? string.Empty,
                            delegatedToAi
                        });
                        await AdvanceTurnLocked();
                    }
                    else if (MathF.Abs(_lastBroadcastTimeSec - _match.Scheduler.RemainingTimeSec) >= 1.0f)
                    {
                        _lastBroadcastTimeSec = _match.Scheduler.RemainingTimeSec;
                        await BroadcastLocked("turn_state", BuildTurnStateLocked());
                    }
                }
                finally
                {
                    _gate.Release();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal room shutdown.
        }
    }

    private async Task ExecuteAiTurnLocked()
    {
        if (_match == null || _match.Phase != MatchPhase.Active) return;
        var active = _match.Scheduler.ActivePlayer;
        if (active == null || !active.IsAi) return;

        var robot = _match.World.FindEntity(active.PlayerId) as AnimalRobot;
        if (robot == null || !robot.IsAlive)
        {
            await AdvanceTurnLocked();
            return;
        }

        var decision = _ai.Decide(robot, _match.World, active.AiDifficulty);
        if (decision.MoveDistancePx > 1f)
        {
            robot.Move(decision.MoveDirection, decision.MoveDistancePx, _match.World);
        }
        robot.Aim(decision.AimAngleDeg, decision.FacingSign);

        var fired = robot.FireWeapon(decision.WeaponSlot, decision.PowerRatio, _match.World);
        if (fired.Count == 0 && decision.WeaponSlot != WeaponSlotType.Basic)
        {
            robot.FireWeapon(WeaponSlotType.Basic, decision.PowerRatio, _match.World);
        }

        _match.World.PumpEvents();
        StepPhysicsUntilSettledLocked(maxSeconds: 5.0f);
        await FlushEventsLocked();
        await BroadcastSnapshotDeltaLocked();
        await AdvanceTurnLocked();
    }

    private async Task AdvanceTurnLocked()
    {
        if (_match == null) return;
        var next = _match.AdvanceTurn();
        await FlushEventsLocked();

        if (_match.Phase == MatchPhase.Finished || next == null)
        {
            await BroadcastLocked("match_finished", new
            {
                roomId = RoomId,
                result = _match.Result
            });
            _loopCts?.Cancel();
            return;
        }

        _lastBroadcastTimeSec = _match.Scheduler.RemainingTimeSec;
        ScheduleAiIfActiveLocked();
        await BroadcastLocked("turn_state", BuildTurnStateLocked());
        await BroadcastSnapshotDeltaLocked();
    }

    private void ScheduleAiIfActiveLocked()
    {
        var active = _match?.Scheduler.ActivePlayer;
        if (active is { IsAi: true })
        {
            _aiTurnScheduled = true;
            _aiThinkTimerSec = 0.75f;
        }
        else
        {
            _aiTurnScheduled = false;
            _aiThinkTimerSec = 0f;
        }
    }

    private void StepPhysicsUntilSettledLocked(float maxSeconds)
    {
        if (_match == null) return;
        const float dt = 1f / 30f;
        float elapsed = 0f;
        while (elapsed < maxSeconds)
        {
            _match.World.Step(dt);
            elapsed += dt;
            if (elapsed > 0.25f)
            {
                var projs = _match.World.GetEntitiesOf<Projectile>();
                bool anyAliveProj = false;
                for (int i = 0; i < projs.Count; i++)
                {
                    if (projs[i].IsAlive) { anyAliveProj = true; break; }
                }
                if (!anyAliveProj)
                {
                    // Settle a few extra frames for falling debris/boulders
                    if (elapsed > 0.8f) break;
                }
            }
        }
        _match.World.PumpEvents();
    }

    private void OnWorldEventDispatched(IWorldEvent ev)
    {
        switch (ev)
        {
            case ExplosionEvent ex:
                _explosionLog.Add(new ExplosionLogEntryDto
                {
                    SequenceIndex = _explosionLog.Count,
                    X = ex.X,
                    Y = ex.Y,
                    Radius = ex.Radius,
                    Shape = ex.Shape,
                    Damage = ex.Damage,
                    SourceId = ex.SourceId,
                    Element = ex.Element
                });
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = ex.EventType,
                    SourceId = ex.SourceId,
                    X = ex.X,
                    Y = ex.Y,
                    Radius = ex.Radius,
                    Value = ex.Damage,
                    Flag = ex.IsCritical,
                    Tag = ex.Element.ToString()
                });
                break;

            case RoarEvent roar:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = roar.EventType,
                    SourceId = roar.SourceId,
                    SpeciesId = roar.SpeciesId,
                    Name = roar.RoarName,
                    X = roar.Origin.X,
                    Y = roar.Origin.Y,
                    Value = roar.Intensity,
                    Tag = roar.Trigger
                });
                break;

            case GaitStepEvent gait:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = gait.EventType,
                    SourceId = gait.SourceId,
                    SpeciesId = gait.SpeciesId,
                    X = gait.Position.X,
                    Y = gait.Position.Y,
                    Value = gait.GaitPhase,
                    Tag = gait.LocomotionMode
                });
                break;

            case GroundTremorEvent tremor:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = tremor.EventType,
                    SourceId = tremor.SourceId,
                    X = tremor.Origin.X,
                    Y = tremor.Origin.Y,
                    Radius = tremor.Radius,
                    Value = tremor.ShiftMax
                });
                break;

            case DamageDealtEvent dmg:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = dmg.EventType,
                    SourceId = dmg.SourceId,
                    TargetId = dmg.TargetId,
                    X = dmg.Position.X,
                    Y = dmg.Position.Y,
                    Value = dmg.FinalDamage,
                    Flag = dmg.IsCritical,
                    Tag = dmg.DamageType.ToString()
                });
                break;

            case StatusAppliedEvent status:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = status.EventType,
                    SourceId = status.SourceId,
                    TargetId = status.TargetId,
                    Name = status.StatusId,
                    Value = status.RemainingTurns,
                    Flag = status.HasVisualBlood,
                    Tag = status.HudIndicator
                });
                break;

            case ProjectileFiredEvent pf:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = pf.EventType,
                    SourceId = pf.OwnerId,
                    TargetId = pf.ProjectileId,
                    Name = pf.WeaponSlot,
                    X = pf.Origin.X,
                    Y = pf.Origin.Y,
                    Flag = pf.TrajectoryVisibleToAll,
                    Tag = pf.Element.ToString()
                });
                break;

            case EntityThrownEvent th:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = th.EventType,
                    SourceId = th.ThrowerId,
                    TargetId = th.TargetId,
                    X = th.ThrowVelocity.X,
                    Y = th.ThrowVelocity.Y,
                    Value = th.ThrowSpeed,
                    Tag = th.ThrowAngleDeg.ToString("F1")
                });
                break;

            case WeatherChangedEvent wc:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = wc.EventType,
                    Name = wc.Current.ToString(),
                    Tag = wc.NextPreview.ToString(),
                    Value = wc.RemainingTurns
                });
                break;

            case WaterSplashEvent ws:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = ws.EventType,
                    SourceId = ws.SourceId,
                    X = ws.X,
                    Y = ws.SurfaceY,
                    Value = ws.Intensity
                });
                break;

            case WaterConductionEvent wcon:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = wcon.EventType,
                    SourceId = wcon.SourceId,
                    X = wcon.StartX,
                    Y = wcon.EndX,
                    Value = wcon.Damage
                });
                break;

            case TunnelCarvedEvent tc:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = tc.EventType,
                    SourceId = tc.SourceId,
                    X = tc.X,
                    Y = tc.Y,
                    Radius = tc.Radius
                });
                break;

            case EntitySpawnedEvent es:
                _pendingEvents.Add(new WorldEventDto
                {
                    EventType = es.EventType,
                    SourceId = es.OwnerId,
                    TargetId = es.EntityId,
                    Name = es.EntityKind,
                    X = es.Position.X,
                    Y = es.Position.Y
                });
                break;
        }
    }

    private async Task FlushEventsLocked()
    {
        if (_pendingEvents.Count == 0) return;
        var batch = _pendingEvents.ToArray();
        _pendingEvents.Clear();
        await BroadcastLocked("world_events", batch);
    }

    private async Task BroadcastSnapshotDeltaLocked()
    {
        if (_match == null) return;
        await BroadcastLocked("entities_snapshot", new
        {
            terrainHashHex = _match.World.Terrain.ComputeStateHashHex(),
            explosionCount = _explosionLog.Count,
            entities = BuildEntitySnapshotsLocked()
        });
    }

    private LobbySnapshotDto BuildLobbySnapshotLocked() => new()
    {
        RoomId = RoomId,
        MapId = MapId,
        MapSeed = MapSeed,
        Mode = Mode,
        Phase = Phase,
        Players = _players.Select(SanitizeSlotForBroadcast).ToList()
    };

    private TurnStateDto BuildTurnStateLocked()
    {
        if (_match == null) return new TurnStateDto();
        var active = _match.Scheduler.ActivePlayer;
        return new TurnStateDto
        {
            TurnNumber = _match.Scheduler.TurnNumber,
            ActivePlayerId = active?.PlayerId ?? string.Empty,
            ActiveTeamId = active?.TeamId ?? -1,
            RemainingTimeSec = MathF.Max(0f, _match.Scheduler.RemainingTimeSec),
            Wind = _match.World.Wind,
            Weather = _match.World.Weather.Current,
            WeatherNextPreview = _match.World.Weather.NextPreview,
            TerrainHashHex = _match.World.Terrain.ComputeStateHashHex()
        };
    }

    private object BuildMatchStartSnapshotLocked() => new
    {
        roomId = RoomId,
        mapId = _activeMap?.MapId ?? MapId,
        mapSeed = MapSeed,
        mode = Mode,
        terrainHashHex = _match?.World.Terrain.ComputeStateHashHex() ?? string.Empty,
        turn = BuildTurnStateLocked(),
        players = _players.Select(SanitizeSlotForBroadcast).ToList(),
        entities = BuildEntitySnapshotsLocked()
    };

    private ReconnectSnapshotDto BuildReconnectSnapshotLocked(string playerId) => new()
    {
        RoomId = RoomId,
        PlayerId = playerId,
        MapId = _activeMap?.MapId ?? MapId,
        MapSeed = MapSeed,
        TerrainHashHex = _match?.World.Terrain.ComputeStateHashHex() ?? string.Empty,
        Turn = BuildTurnStateLocked(),
        Explosions = _explosionLog.ToList(),
        Entities = BuildEntitySnapshotsLocked(),
        Players = _players.Select(SanitizeSlotForBroadcast).ToList()
    };

    private List<EntitySnapshotDto> BuildEntitySnapshotsLocked()
    {
        var list = new List<EntitySnapshotDto>();
        if (_match == null) return list;

        foreach (var e in _match.World.Entities)
        {
            if (e is AnimalRobot r)
            {
                list.Add(new EntitySnapshotDto
                {
                    Id = r.Id,
                    Kind = "robot",
                    SpeciesId = r.SpeciesId,
                    TeamId = r.TeamId,
                    X = r.Position.X,
                    Y = r.Position.Y,
                    FacingSign = r.Motion.FacingSign,
                    AimAngleDeg = r.AimAngleDeg,
                    Hp = r.Hp,
                    MaxHp = r.MaxHp,
                    Fuel = r.Fuel,
                    MaxFuel = r.EffectiveMaxFuel,
                    UltimateGauge = r.UltimateGauge,
                    IsAlive = r.IsAlive,
                    IsSubmerged = r.IsSubmerged,
                    IsCamouflaged = r.Motion.IsCamouflaged,
                    HasBleedAlert = r.HasBleedAlert,
                    HasSurfaceWarning = r.Motion.HasSurfaceWarning,
                    ShellRetracted = r.Motion.ShellRetracted,
                    IsAirborne = r.Motion.IsAirborne,
                    IsBurrowed = r.Motion.IsBurrowed,
                    IsRoaring = r.Motion.IsRoaring,
                    ActiveRoarName = r.Motion.ActiveRoarName,
                    Locomotion = r.Motion.Locomotion.ToString().ToLowerInvariant(),
                    GaitPhase = r.Motion.GaitPhase
                });
            }
            else if (e is WolfPup pup)
            {
                list.Add(new EntitySnapshotDto
                {
                    Id = pup.Id,
                    Kind = "wolf_pup",
                    SpeciesId = "wolf_pup",
                    TeamId = pup.TeamId,
                    X = pup.Position.X,
                    Y = pup.Position.Y,
                    Hp = pup.Hp,
                    MaxHp = pup.MaxHp,
                    IsAlive = pup.IsAlive
                });
            }
            else if (e is RollingBoulder b)
            {
                list.Add(new EntitySnapshotDto
                {
                    Id = b.Id,
                    Kind = "boulder",
                    SpeciesId = "boulder",
                    TeamId = -1,
                    X = b.Position.X,
                    Y = b.Position.Y,
                    Hp = b.Hp,
                    MaxHp = b.MaxHp,
                    IsAlive = b.IsAlive
                });
            }
        }
        return list;
    }

    private int ResolveTeamIdLocked(int preferredTeamId, int slotIndex)
    {
        if (preferredTeamId >= 0 && preferredTeamId <= 7)
            return preferredTeamId;

        return Mode switch
        {
            GameModeType.FreeForAll => slotIndex,
            GameModeType.Team2 => slotIndex % 2,
            GameModeType.Team3 => slotIndex % 3,
            GameModeType.Team4 => slotIndex % 4,
            GameModeType.SingleAi => slotIndex == 0 ? 0 : 1,
            _ => slotIndex % 2
        };
    }

    private static Vec2f ResolveSpawnPosition(MapDefinition map, int slotIndex, float radius, ChunkedTerrain terrain)
    {
        if (map.SpawnPoints.Count > 0)
        {
            var sp = map.SpawnPoints[slotIndex % map.SpawnPoints.Count];
            if (terrain.FindSurfaceY(sp.X, 0f, terrain.Height, out float groundY, out _))
                return new Vec2f(sp.X, groundY - radius);
            return new Vec2f(sp.X, sp.Y);
        }

        float x = 140f + slotIndex * 160f;
        terrain.FindSurfaceY(x, 0f, terrain.Height, out float gy, out _);
        return new Vec2f(x, gy - radius);
    }

    private static PlayerSlot SanitizeSlotForBroadcast(PlayerSlot slot) => new()
    {
        PlayerId = slot.PlayerId,
        DisplayName = slot.DisplayName,
        TeamId = slot.TeamId,
        RobotId = slot.RobotId,
        IsAi = slot.IsAi,
        AiDifficulty = slot.AiDifficulty,
        IsReady = slot.IsReady,
        IsConnected = slot.IsConnected,
        ReconnectToken = string.Empty, // Never leak reconnect tokens to other players!
        ConsecutiveTimeouts = slot.ConsecutiveTimeouts
    };

    private static string PickDefaultRobotForIndex(int index)
    {
        string[] roster = ["lion", "giraffe", "elephant", "turtle", "chameleon", "leopard", "eagle", "rhinoceros", "crocodile", "wolf", "mole", "shark"];
        return roster[index % roster.Length];
    }

    private byte[] EncodeEnvelope<T>(string type, T payload)
    {
        var envelope = new WireEnvelope
        {
            Type = type,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            RoomId = RoomId,
            PayloadJson = JsonSerializer.Serialize(payload, SharedDataCatalog.JsonOptions)
        };
        return JsonSerializer.SerializeToUtf8Bytes(envelope, SharedDataCatalog.JsonOptions);
    }

    private async Task SendToAsync<T>(ClientConnection conn, string type, T payload)
    {
        if (!conn.IsOpen) return;
        await conn.SendTextAsync(EncodeEnvelope(type, payload));
    }

    private async Task BroadcastLocked<T>(string type, T payload)
    {
        if (_connections.Count == 0) return;
        byte[] packet = EncodeEnvelope(type, payload);
        foreach (var conn in _connections.Values)
        {
            if (conn.IsOpen)
                await conn.SendTextAsync(packet);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        if (_loopCts != null)
        {
            _loopCts.Cancel();
            if (_loopTask != null)
            {
                try { await _loopTask; } catch { }
            }
            _loopCts.Dispose();
            _loopCts = null;
        }

        if (_match != null)
            _match.World.EventDispatched -= OnWorldEventDispatched;

        _gate.Dispose();
    }
}

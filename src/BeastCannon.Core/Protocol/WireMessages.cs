using System.Collections.Generic;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;

namespace BeastCannon.Core.Protocol
{
    public sealed class WireEnvelope
    {
        public string Type { get; set; } = string.Empty;
        public long ServerTimeMs { get; set; }
        public string RoomId { get; set; } = string.Empty;
        public string PayloadJson { get; set; } = "{}";
    }

    public sealed class CreateRoomRequest
    {
        public string RoomName { get; set; } = "Beast Arena";
        public string HostName { get; set; } = "Host";
        public string RobotId { get; set; } = "lion";
        public string MapId { get; set; } = "emerald_cliff";
        public GameModeType Mode { get; set; } = GameModeType.Team2;
        public int MaxPlayers { get; set; } = 8;
        public float TurnDurationSec { get; set; } = 15f;
    }

    public sealed class JoinRoomRequest
    {
        public string RoomId { get; set; } = string.Empty;
        public string PlayerName { get; set; } = "Player";
        public string RobotId { get; set; } = "lion";
        public int PreferredTeamId { get; set; } = 0;
        public string ReconnectToken { get; set; } = string.Empty;
    }

    public sealed class RoomSummaryDto
    {
        public string RoomId { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public string MapId { get; set; } = "emerald_cliff";
        public GameModeType Mode { get; set; } = GameModeType.Team2;
        public int PlayerCount { get; set; }
        public int MaxPlayers { get; set; } = 8;
        public MatchPhase Phase { get; set; } = MatchPhase.Lobby;
        public string HostAddress { get; set; } = string.Empty;
        public int Port { get; set; } = 7777;
    }

    public sealed class LobbySnapshotDto
    {
        public string RoomId { get; set; } = string.Empty;
        public string MapId { get; set; } = "emerald_cliff";
        public int MapSeed { get; set; }
        public GameModeType Mode { get; set; } = GameModeType.Team2;
        public MatchPhase Phase { get; set; } = MatchPhase.Lobby;
        public List<PlayerSlot> Players { get; set; } = new List<PlayerSlot>();
    }

    public sealed class PlayerCommandDto
    {
        public string PlayerId { get; set; } = string.Empty;
        public string CommandType { get; set; } = string.Empty; // move, aim, fire, item, context, end_turn
        public float Direction { get; set; }
        public float DistancePx { get; set; }
        public float AimAngleDeg { get; set; }
        public float PowerRatio { get; set; }
        public WeaponSlotType WeaponSlot { get; set; } = WeaponSlotType.Basic;
        public ConsumableItemType ItemType { get; set; } = ConsumableItemType.RepairKit;
        public float TargetX { get; set; }
        public float TargetY { get; set; }
    }

    public sealed class PingEmoteDto
    {
        public string SenderId { get; set; } = string.Empty;
        public int TeamId { get; set; }
        public string Kind { get; set; } = "ping"; // ping | emote
        public string Code { get; set; } = "attack"; // attack, danger, boulder, bush, roar, wave
        public float X { get; set; }
        public float Y { get; set; }
    }

    public sealed class ExplosionLogEntryDto
    {
        public int SequenceIndex { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; }
        public BlastShape Shape { get; set; }
        public float Damage { get; set; }
        public string SourceId { get; set; } = string.Empty;
        public ElementTag Element { get; set; }
    }

    public sealed class EntitySnapshotDto
    {
        public string Id { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string SpeciesId { get; set; } = string.Empty;
        public int TeamId { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float FacingSign { get; set; } = 1f;
        public float AimAngleDeg { get; set; }
        public float Hp { get; set; }
        public float MaxHp { get; set; }
        public float Fuel { get; set; }
        public float MaxFuel { get; set; }
        public float UltimateGauge { get; set; }
        public bool IsAlive { get; set; } = true;
        public bool IsSubmerged { get; set; }
        public bool IsCamouflaged { get; set; }
        public bool HasBleedAlert { get; set; }
        public bool HasSurfaceWarning { get; set; }
        public bool ShellRetracted { get; set; }
        public bool IsAirborne { get; set; }
        public bool IsBurrowed { get; set; }
        public bool IsRoaring { get; set; }
        public string ActiveRoarName { get; set; } = string.Empty;
        public string Locomotion { get; set; } = "idle";
        public float GaitPhase { get; set; }
    }

    public sealed class TurnStateDto
    {
        public int TurnNumber { get; set; }
        public string ActivePlayerId { get; set; } = string.Empty;
        public int ActiveTeamId { get; set; }
        public float RemainingTimeSec { get; set; }
        public float Wind { get; set; }
        public WeatherType Weather { get; set; }
        public WeatherType WeatherNextPreview { get; set; }
        public string TerrainHashHex { get; set; } = string.Empty;
    }

    /// <summary>
    /// Ultra-lightweight deterministic reconnect snapshot: mapSeed + cumulative ExplosionEvent log + entities.
    /// Never transmits terrain bitmaps!
    /// </summary>
    public sealed class ReconnectSnapshotDto
    {
        public string RoomId { get; set; } = string.Empty;
        public string PlayerId { get; set; } = string.Empty;
        public string MapId { get; set; } = string.Empty;
        public int MapSeed { get; set; }
        public string TerrainHashHex { get; set; } = string.Empty;
        public TurnStateDto Turn { get; set; } = new TurnStateDto();
        public List<ExplosionLogEntryDto> Explosions { get; set; } = new List<ExplosionLogEntryDto>();
        public List<EntitySnapshotDto> Entities { get; set; } = new List<EntitySnapshotDto>();
        public List<PlayerSlot> Players { get; set; } = new List<PlayerSlot>();
    }

    public sealed class WorldEventDto
    {
        public string EventType { get; set; } = string.Empty;
        public string SourceId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public string SpeciesId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; }
        public float Value { get; set; }
        public bool Flag { get; set; }
        public string Tag { get; set; } = string.Empty;
    }
}

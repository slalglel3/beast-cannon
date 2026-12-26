using System.Collections.Generic;
using BeastCannon.Core.Entities.Robots;

namespace BeastCannon.Core.Match
{
    public enum GameModeType
    {
        FreeForAll = 0,
        Team2 = 1,
        Team3 = 2,
        Team4 = 3,
        Asymmetric = 4,
        SingleAi = 5
    }

    public enum AiDifficulty
    {
        Easy = 0,
        Normal = 1,
        Tactical = 2,
        Master = 3
    }

    public sealed class PlayerSlot
    {
        public string PlayerId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public int TeamId { get; set; }
        public string RobotId { get; set; } = "lion";
        public bool IsAi { get; set; }
        public AiDifficulty AiDifficulty { get; set; } = AiDifficulty.Normal;
        public bool IsReady { get; set; }
        public bool IsConnected { get; set; } = true;
        public string ReconnectToken { get; set; } = string.Empty;
        public int ConsecutiveTimeouts { get; set; }
    }

    public sealed class MatchConfig
    {
        public GameModeType Mode { get; set; } = GameModeType.Team2;
        public string MapId { get; set; } = "emerald_cliff";
        public int MapSeed { get; set; } = 1337;
        public float TurnDurationSec { get; set; } = 15f;
        public int MaxPlayers { get; set; } = 8;
        public List<PlayerSlot> Players { get; set; } = new List<PlayerSlot>();
    }
}

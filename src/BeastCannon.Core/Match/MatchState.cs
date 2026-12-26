using System.Collections.Generic;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Match
{
    public enum MatchPhase
    {
        Lobby = 0,
        Active = 1,
        Resolving = 2,
        Finished = 3
    }

    public sealed class MatchResult
    {
        public bool IsDraw { get; set; }
        public int WinningTeamId { get; set; } = -1;
        public List<string> WinningPlayerIds { get; set; } = new List<string>();
        public int TotalTurns { get; set; }
        public string FinalTerrainHash { get; set; } = string.Empty;
    }

    public sealed class MatchState
    {
        public MatchPhase Phase { get; set; } = MatchPhase.Lobby;
        public MatchConfig Config { get; }
        public WorldContext World { get; }
        public TurnScheduler Scheduler { get; }
        public MatchResult? Result { get; private set; }

        public MatchState(MatchConfig config, WorldContext world, TurnScheduler? scheduler = null)
        {
            Config = config;
            World = world;
            Scheduler = scheduler ?? new TurnScheduler(config.TurnDurationSec);
        }

        public void StartMatch()
        {
            Scheduler.Initialize(Config.Players);
            Phase = MatchPhase.Active;
            AdvanceTurn();
        }

        public PlayerSlot? AdvanceTurn()
        {
            var prev = Scheduler.ActivePlayer;
            if (prev != null)
            {
                World.Publish(new TurnEvent(Scheduler.TurnNumber, prev.PlayerId, prev.TeamId, isTurnStart: false));
                World.PumpEvents();
            }

            if (CheckVictory(out var result))
            {
                Result = result;
                Phase = MatchPhase.Finished;
                return null;
            }

            var weatherChange = World.Weather.AdvanceTurn(World);
            if (weatherChange != null)
            {
                World.PumpEvents();
            }

            // Slightly shift wind each turn deterministically
            float windDelta = World.Rng.Range(-3.5f, 3.5f);
            World.Wind = System.Math.Clamp(World.Wind + windDelta, -10f, 10f);

            var next = Scheduler.AdvanceToNextAlive(pid =>
            {
                var e = World.FindEntity(pid);
                return e != null && e.IsAlive;
            });

            if (next != null)
            {
                World.TurnNumber = Scheduler.TurnNumber;
                World.Publish(new TurnEvent(Scheduler.TurnNumber, next.PlayerId, next.TeamId, isTurnStart: true));
                World.PumpEvents();
            }
            return next;
        }

        public bool CheckVictory(out MatchResult? result)
        {
            var aliveRobots = World.GetEntitiesOf<AnimalRobot>();
            var aliveTeams = new HashSet<int>();
            var alivePlayers = new List<AnimalRobot>();

            for (int i = 0; i < aliveRobots.Count; i++)
            {
                if (!aliveRobots[i].IsAlive) continue;
                alivePlayers.Add(aliveRobots[i]);
                aliveTeams.Add(aliveRobots[i].TeamId);
            }

            if (alivePlayers.Count == 0)
            {
                result = new MatchResult
                {
                    IsDraw = true,
                    TotalTurns = Scheduler.TurnNumber,
                    FinalTerrainHash = World.Terrain.ComputeStateHashHex()
                };
                return true;
            }

            if (aliveTeams.Count == 1)
            {
                int winTeam = alivePlayers[0].TeamId;
                var winners = new List<string>();
                for (int i = 0; i < alivePlayers.Count; i++)
                {
                    winners.Add(alivePlayers[i].Id);
                }
                result = new MatchResult
                {
                    IsDraw = false,
                    WinningTeamId = winTeam,
                    WinningPlayerIds = winners,
                    TotalTurns = Scheduler.TurnNumber,
                    FinalTerrainHash = World.Terrain.ComputeStateHashHex()
                };
                return true;
            }

            result = null;
            return false;
        }
    }
}

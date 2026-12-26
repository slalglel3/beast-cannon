using System;
using System.Collections.Generic;
using System.Linq;

namespace BeastCannon.Core.Match
{
    /// <summary>
    /// Strict sequential round-robin team-interleaved turn scheduler.
    /// Supports 2..8 players across FFA, 2/3/4 teams, and asymmetric rosters.
    /// Fixed 15s turn timer + AFK -> AI delegation after 2 consecutive timeouts.
    /// </summary>
    public sealed class TurnScheduler
    {
        public const int MaxPlayersLimit = 8;
        public const float DefaultTurnDurationSec = 15f;
        public const int TimeoutLimitForAiDelegate = 2;

        private readonly List<PlayerSlot> _order = new List<PlayerSlot>();
        private int _cursor = -1;

        public IReadOnlyList<PlayerSlot> TurnOrder => _order;
        public int TurnNumber { get; private set; }
        public float TurnDurationSec { get; }
        public float RemainingTimeSec { get; private set; }
        public PlayerSlot? ActivePlayer => (_cursor >= 0 && _cursor < _order.Count) ? _order[_cursor] : null;

        public TurnScheduler(float turnDurationSec = DefaultTurnDurationSec)
        {
            TurnDurationSec = turnDurationSec > 0f ? turnDurationSec : DefaultTurnDurationSec;
            RemainingTimeSec = TurnDurationSec;
        }

        /// <summary>
        /// Builds round-robin team-interleaved turn order (e.g., T1-A -> T2-A -> T3-A -> T1-B -> T2-B -> T3-B).
        /// </summary>
        public void Initialize(IEnumerable<PlayerSlot> players)
        {
            _order.Clear();
            _cursor = -1;
            TurnNumber = 0;

            var valid = players.Take(MaxPlayersLimit).ToList();
            if (valid.Count == 0) return;

            var groups = valid
                .GroupBy(p => p.TeamId)
                .OrderBy(g => g.Key)
                .Select(g => new Queue<PlayerSlot>(g))
                .ToList();

            bool added;
            do
            {
                added = false;
                for (int i = 0; i < groups.Count; i++)
                {
                    if (groups[i].Count > 0)
                    {
                        _order.Add(groups[i].Dequeue());
                        added = true;
                    }
                }
            } while (added);
        }

        public PlayerSlot? AdvanceToNextAlive(Func<string, bool> isAlivePredicate)
        {
            if (_order.Count == 0) return null;

            for (int attempts = 0; attempts < _order.Count; attempts++)
            {
                _cursor = (_cursor + 1) % _order.Count;
                var candidate = _order[_cursor];
                if (isAlivePredicate(candidate.PlayerId))
                {
                    TurnNumber++;
                    RemainingTimeSec = TurnDurationSec;
                    return candidate;
                }
            }

            return null;
        }

        public void RecordPlayerAction()
        {
            if (ActivePlayer != null)
            {
                ActivePlayer.ConsecutiveTimeouts = 0;
            }
        }

        /// <summary>Ticks turn countdown. Returns true if the active turn expired.</summary>
        public bool TickTimer(float dt, out bool delegatedToAi)
        {
            delegatedToAi = false;
            if (ActivePlayer == null || dt <= 0f) return false;

            RemainingTimeSec -= dt;
            if (RemainingTimeSec > 0f) return false;

            RemainingTimeSec = 0f;
            ActivePlayer.ConsecutiveTimeouts++;
            if (ActivePlayer.ConsecutiveTimeouts >= TimeoutLimitForAiDelegate && !ActivePlayer.IsAi)
            {
                ActivePlayer.IsAi = true;
                delegatedToAi = true;
            }
            return true;
        }

        public void ForceTimeout(out bool delegatedToAi)
        {
            RemainingTimeSec = 0f;
            delegatedToAi = false;
            if (ActivePlayer == null) return;
            ActivePlayer.ConsecutiveTimeouts++;
            if (ActivePlayer.ConsecutiveTimeouts >= TimeoutLimitForAiDelegate && !ActivePlayer.IsAi)
            {
                ActivePlayer.IsAi = true;
                delegatedToAi = true;
            }
        }
    }
}

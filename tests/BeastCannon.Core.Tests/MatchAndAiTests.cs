using System.Collections.Generic;
using System.Linq;
using BeastCannon.Core.Match;
using Xunit;

namespace BeastCannon.Core.Tests
{
    public sealed class MatchAndAiTests
    {
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void TurnScheduler_8Players_InterleavesTeamsRoundRobinWithoutMonopolizing(int teamCount)
        {
            var players = new List<PlayerSlot>();
            for (int i = 0; i < 8; i++)
            {
                players.Add(new PlayerSlot
                {
                    PlayerId = $"p{i + 1}",
                    DisplayName = $"Player {i + 1}",
                    TeamId = i % teamCount,
                    RobotId = "lion"
                });
            }

            var scheduler = new TurnScheduler(15f);
            scheduler.Initialize(players);

            Assert.Equal(8, scheduler.TurnOrder.Count);
            Assert.Equal(15f, scheduler.TurnDurationSec);

            var visitedTeams = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                var active = scheduler.AdvanceToNextAlive(_ => true);
                Assert.NotNull(active);
                visitedTeams.Add(active!.TeamId);
            }

            // Consecutive turns should never stay on the same team when all teams have players
            for (int i = 1; i < visitedTeams.Count; i++)
            {
                Assert.NotEqual(visitedTeams[i - 1], visitedTeams[i]);
            }

            // Each team should appear equally in first round (for 2 and 4 teams)
            if (8 % teamCount == 0)
            {
                foreach (var g in visitedTeams.GroupBy(t => t))
                {
                    Assert.Equal(8 / teamCount, g.Count());
                }
            }
        }

        [Fact]
        public void TurnScheduler_15sTimeout_TwoConsecutiveTimeoutsDelegateToAi()
        {
            var p1 = new PlayerSlot { PlayerId = "p1", TeamId = 0, IsAi = false };
            var p2 = new PlayerSlot { PlayerId = "p2", TeamId = 1, IsAi = false };
            var scheduler = new TurnScheduler(15f);
            scheduler.Initialize(new[] { p1, p2 });

            scheduler.AdvanceToNextAlive(_ => true);
            Assert.Equal("p1", scheduler.ActivePlayer!.PlayerId);

            // First timeout: NOT delegated yet
            bool expired1 = scheduler.TickTimer(15f, out bool delegated1);
            Assert.True(expired1);
            Assert.False(delegated1);
            Assert.False(p1.IsAi);
            Assert.Equal(1, p1.ConsecutiveTimeouts);

            // Advance to p2, then back to p1
            scheduler.AdvanceToNextAlive(_ => true);
            scheduler.AdvanceToNextAlive(_ => true);
            Assert.Equal("p1", scheduler.ActivePlayer!.PlayerId);

            // Second consecutive timeout: delegates to AI!
            bool expired2 = scheduler.TickTimer(15f, out bool delegated2);
            Assert.True(expired2);
            Assert.True(delegated2);
            Assert.True(p1.IsAi);
        }
    }
}

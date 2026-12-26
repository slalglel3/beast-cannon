using System.Collections.Generic;
using BeastCannon.Core.Entities.Summons;
using BeastCannon.Core.Math;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Pack summoner that spawns one independent WolfPup per turn (max 5 active).
    /// Each pup moves away from Wolf each turn, bites & detonates on enemy contact,
    /// or self-destructs at turn 5 with an ExplosionEvent that destroys ChunkedTerrain.
    /// </summary>
    public sealed class WolfRobot : AnimalRobot
    {
        private int _pupSequence;

        public int MaxActivePups { get; }
        public int PupMaxTurns { get; }
        public float PupStepDist { get; }
        public float PupBiteDamage { get; }
        public float PupCraterRadius { get; }

        public WolfRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            MaxActivePups = (int)System.Math.Round(definition.GetParam("maxActivePups", 5f));
            PupMaxTurns = (int)System.Math.Round(definition.GetParam("pupMaxTurns", 5f));
            PupStepDist = definition.GetParam("pupStepDist", 28f);
            PupBiteDamage = definition.GetParam("pupBiteDamage", 65f);
            PupCraterRadius = definition.GetParam("pupCraterRadius", 34f);
        }

        public List<WolfPup> GetActivePups(WorldContext ctx)
        {
            var result = new List<WolfPup>();
            for (int i = 0; i < ctx.Entities.Count; i++)
            {
                if (ctx.Entities[i] is WolfPup pup && pup.IsAlive && !pup.HasDetonated && pup.OwnerId == Id)
                {
                    result.Add(pup);
                }
            }
            return result;
        }

        public WolfPup? TrySummonPup(WorldContext ctx)
        {
            if (!IsAlive) return null;
            var active = GetActivePups(ctx);
            if (active.Count >= MaxActivePups) return null;

            _pupSequence++;
            float spawnX = System.Math.Clamp(Position.X + Motion.FacingSign * (Radius + 16f), 16f, ctx.Terrain.Width - 16f);
            float spawnY = Position.Y;
            if (ctx.Terrain.FindSurfaceY(spawnX, System.Math.Max(0f, Position.Y - 40f), 120f, out float surfY, out _))
            {
                spawnY = surfY - 14f;
            }

            var pup = new WolfPup(
                id: $"{Id}_pup_{_pupSequence}",
                ownerId: Id,
                teamId: TeamId,
                spawnPos: new Vec2f(spawnX, spawnY));
            ctx.AddEntity(pup);
            EmitRoar("summon_howl", ctx, 1.15f);
            return pup;
        }

        public override void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            base.OnTurnStarted(ev, ctx);
            if (!IsAlive || ev.ActivePlayerId != Id) return;
            TrySummonPup(ctx);
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            EmitRoar("howl", ctx, 1.1f);
            return TrySummonPup(ctx) != null;
        }
    }
}

using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// All-Rounder leader with a 20% critical strike chance dealing 2.0x outgoing damage
    /// and emitting a golden RoarEvent on crits and periodic idle moments.
    /// </summary>
    public sealed class LionRobot : AnimalRobot
    {
        public float CritChance { get; }
        public float CritMultiplier { get; }

        public LionRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            CritChance = definition.GetParam("critChance", 0.20f);
            CritMultiplier = definition.GetParam("critMultiplier", 2.0f);
        }

        public override void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx)
        {
            base.ModifyOutgoingDamage(dmg, ctx);
            if (ctx.Rng.Chance(CritChance))
            {
                dmg.IsCritical = true;
                dmg.Multiplier *= CritMultiplier;
                EmitRoar("crit", ctx, 1.25f);
            }
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            EmitRoar("roar_command", ctx, 1.2f);
            return true;
        }
    }
}

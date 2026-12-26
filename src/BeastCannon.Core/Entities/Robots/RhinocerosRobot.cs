using System;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Heavy armored ramming juggernaut. Colliding with another AnimalRobot or RollingBoulder
    /// applies RamSelfDamage (40) to itself, RamTargetDamage (95) to the target, and
    /// RamPushForce (220) knockback impulse (with cooldown).
    /// </summary>
    public sealed class RhinocerosRobot : AnimalRobot
    {
        public float RamSelfDamage { get; }
        public float RamTargetDamage { get; }
        public float RamPushForce { get; }
        public int RamCooldown { get; }
        public int RamCooldownRemaining { get; private set; }

        public RhinocerosRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            RamSelfDamage = definition.GetParam("ramSelfDamage", 40f);
            RamTargetDamage = definition.GetParam("ramTargetDamage", 95f);
            RamPushForce = definition.GetParam("ramPushForce", 220f);
            RamCooldown = (int)MathF.Round(definition.GetParam("ramCooldown", 1f));
        }

        public override void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            base.OnTurnStarted(ev, ctx);
            if (ev.ActivePlayerId == Id && RamCooldownRemaining > 0)
            {
                RamCooldownRemaining--;
            }
        }

        public override void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx)
        {
            if (!IsAlive || !other.IsAlive || RamCooldownRemaining > 0) return;

            bool isValidTarget = other is AnimalRobot || other is RollingBoulder;
            if (!isValidTarget) return;

            if (other is AnimalRobot otherRobot && otherRobot.TeamId == TeamId && TeamId >= 0)
            {
                return;
            }

            RamCooldownRemaining = RamCooldown;

            // Compute knockback direction away from Rhinoceros
            Vec2f delta = other.Position - Position;
            float pushSign = MathF.Abs(delta.X) > 0.01f ? (delta.X >= 0f ? 1f : -1f) : Motion.FacingSign;
            Vec2f pushDir = new Vec2f(pushSign, -0.22f).Normalized();

            if (other is IDamageable targetDmg)
            {
                targetDmg.ReceiveDamage(new DamageContext
                {
                    Source = this,
                    Target = other,
                    BaseDamage = RamTargetDamage,
                    Type = DamageType.Ram
                }, ctx);
            }

            other.ApplyImpulse(pushDir * RamPushForce);

            // Apply recoil self-damage
            ReceiveDamage(new DamageContext
            {
                Source = this,
                Target = this,
                BaseDamage = RamSelfDamage,
                Type = DamageType.Ram
            }, ctx);

            EmitRoar("ram_snort", ctx, 1.15f);
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            float dir = targetDir.HasValue && MathF.Abs(targetDir.Value.X) > 0.01f
                ? targetDir.Value.X
                : Motion.FacingSign;
            float moved = Move(dir, 55f, ctx);
            EmitRoar("charge_snort", ctx, 1.1f);
            return moved > 0.5f;
        }
    }
}

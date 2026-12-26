using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Aquatic hunter that attaches a STRICTLY BLOODLESS BleedStatusEffect (3 ticks x 35 dmg,
    /// HasVisualBlood = false, HudIndicator = BleedAlert) to IStatusAffectable targets.
    /// Enjoys full speed in water, breaching leap, and suffers dry-land desiccation damage per turn.
    /// </summary>
    public sealed class SharkRobot : AnimalRobot
    {
        public int BleedTicks { get; }
        public float BleedTickDamage { get; }
        public bool HasVisualBlood => false;
        public HudStatusIndicator HudIndicator => HudStatusIndicator.BleedAlert;
        public float DryLandDamage { get; }
        public float BreachSpeed { get; }

        public SharkRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            BleedTicks = (int)System.Math.Round(definition.GetParam("bleedTicks", 3f));
            BleedTickDamage = definition.GetParam("bleedTickDamage", 35f);
            DryLandDamage = definition.GetParam("dryLandDamage", 45f);
            BreachSpeed = definition.GetParam("breachSpeed", 420f);
        }

        public override void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx)
        {
            base.ModifyOutgoingDamage(dmg, ctx);

            if (dmg.Target == null || dmg.Target is IStatusAffectable)
            {
                bool alreadyAttached = false;
                for (int i = 0; i < dmg.OnHitStatuses.Count; i++)
                {
                    if (dmg.OnHitStatuses[i] is BleedStatusEffect)
                    {
                        alreadyAttached = true;
                        break;
                    }
                }
                if (!alreadyAttached)
                {
                    dmg.OnHitStatuses.Add(new BleedStatusEffect(BleedTicks, BleedTickDamage, Id));
                }
            }
        }

        protected override bool TryAdvancePosition(float dirSign, float nextX, float stepPx, WorldContext ctx, out float fuelCost)
        {
            if (IsSubmerged)
            {
                // Full aquatic freedom and low drag in water
                fuelCost = stepPx * Definition.FuelPerPx * 0.70f;
                if (Fuel < fuelCost * 0.25f) return false;
                Position = new Vec2f(nextX, Position.Y);
                Motion.Locomotion = LocomotionMode.Swim;
                return true;
            }
            return base.TryAdvancePosition(dirSign, nextX, stepPx, ctx, out fuelCost);
        }

        public bool BreachLeap(float direction, WorldContext ctx)
        {
            if (!IsAlive || IsGrabbed || Fuel < 15f) return false;
            float dirSign = MathF.Abs(direction) > 0.01f ? (direction >= 0f ? 1f : -1f) : Motion.FacingSign;
            Motion.FacingSign = dirSign;
            FacingAngleDeg = dirSign >= 0f ? 0f : 180f;
            Fuel = MathF.Max(0f, Fuel - 15f);
            Velocity = new Vec2f(dirSign * BreachSpeed * 0.55f, -BreachSpeed * 0.75f);
            IsGrounded = false;
            Motion.Locomotion = LocomotionMode.Jump;

            if (IsSubmerged)
            {
                ctx.Water.AddSplash(Position.X, 95f, ctx, Id);
            }
            EmitRoar("breach_chomp", ctx, 1.1f);
            return true;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            float dir = targetDir.HasValue && MathF.Abs(targetDir.Value.X) > 0.01f
                ? targetDir.Value.X
                : Motion.FacingSign;
            return BreachLeap(dir, ctx);
        }
    }
}

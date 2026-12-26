using System;
using System.Collections.Generic;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.AI
{
    public sealed class AiDecision
    {
        public float MoveDirection { get; set; }
        public float MoveDistancePx { get; set; }
        public float AimAngleDeg { get; set; } = 45f;
        public float FacingSign { get; set; } = 1f;
        public float PowerRatio { get; set; } = 0.6f;
        public WeaponSlotType WeaponSlot { get; set; } = WeaponSlotType.Basic;
        public bool TriggerContextAction { get; set; }
        public string? TargetEntityId { get; set; }
        public string TacticalReason { get; set; } = "direct";
    }

    /// <summary>
    /// Four-tier tactical AI (Easy, Normal, Tactical, Master).
    /// Supports ballistic wind solving, boulder undermining, water electrocution,
    /// bush stealth seeking, and team focus fire.
    /// </summary>
    public sealed class TacticalAI
    {
        public AiDecision Decide(AnimalRobot actor, WorldContext ctx, AiDifficulty difficulty)
        {
            var decision = new AiDecision();
            var enemies = FindVisibleEnemies(actor, ctx);
            if (enemies.Count == 0)
            {
                decision.TacticalReason = "no_target";
                return decision;
            }

            // Pick target based on difficulty
            AnimalRobot target = SelectTarget(actor, enemies, ctx, difficulty);
            decision.TargetEntityId = target.Id;
            decision.FacingSign = target.Position.X >= actor.Position.X ? 1f : -1f;

            // Movement heuristic: Normal+ seeks nearby bush stealth cover if not already inside
            if (difficulty >= AiDifficulty.Normal && !actor.IsInBush && actor.Fuel > 20f)
            {
                var bushes = ctx.GetEntitiesOf<BushObject>();
                BushObject? nearestBush = null;
                float bestDist = 110f;
                for (int i = 0; i < bushes.Count; i++)
                {
                    if (!bushes[i].ProvidesStealth) continue;
                    float d = MathF.Abs(bushes[i].Position.X - actor.Position.X);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearestBush = bushes[i];
                    }
                }
                if (nearestBush != null)
                {
                    decision.MoveDirection = nearestBush.Position.X >= actor.Position.X ? 1f : -1f;
                    decision.MoveDistancePx = MathF.Min(bestDist, 70f);
                    decision.TacticalReason = "seek_bush";
                }
            }

            // Tactical+: prefer undermining a cliffside boulder above enemies
            Vec2f aimTarget = target.Position;
            if (difficulty >= AiDifficulty.Tactical)
            {
                var boulders = ctx.GetEntitiesOf<RollingBoulder>();
                for (int i = 0; i < boulders.Count; i++)
                {
                    var b = boulders[i];
                    if (!b.IsAlive) continue;
                    bool aboveEnemy = b.Position.Y < target.Position.Y - 25f && MathF.Abs(b.Position.X - target.Position.X) < 180f;
                    if (aboveEnemy)
                    {
                        aimTarget = new Vec2f(b.Position.X, b.Position.Y + b.Radius + 6f);
                        decision.TacticalReason = "undermine_boulder";
                        break;
                    }
                }

                // Prefer electric shot if target is in water
                if (target.IsSubmerged && HasWeaponWithElement(actor, ElementTag.Electric, out var elecSlot))
                {
                    decision.WeaponSlot = elecSlot;
                    decision.TacticalReason = "electrocute_water";
                }
                else if (actor.UltimateGauge >= 100f)
                {
                    decision.WeaponSlot = WeaponSlotType.Ultimate;
                }
                else if (actor.WeaponCooldowns[(int)WeaponSlotType.Special] == 0)
                {
                    decision.WeaponSlot = WeaponSlotType.Special;
                }
            }

            // Solve ballistic launch parameters accounting for wind & gravity
            SolveBallisticShot(actor, aimTarget, ctx, out float angleDeg, out float powerRatio);

            // Apply difficulty scatter
            float angleErr, powerErr;
            switch (difficulty)
            {
                case AiDifficulty.Easy:
                    angleErr = ctx.Rng.Range(-14f, 14f);
                    powerErr = ctx.Rng.Range(-0.22f, 0.22f);
                    break;
                case AiDifficulty.Normal:
                    angleErr = ctx.Rng.Range(-7f, 7f);
                    powerErr = ctx.Rng.Range(-0.12f, 0.12f);
                    break;
                case AiDifficulty.Tactical:
                    angleErr = ctx.Rng.Range(-3f, 3f);
                    powerErr = ctx.Rng.Range(-0.05f, 0.05f);
                    break;
                default: // Master
                    angleErr = ctx.Rng.Range(-0.8f, 0.8f);
                    powerErr = ctx.Rng.Range(-0.015f, 0.015f);
                    break;
            }

            decision.AimAngleDeg = System.Math.Clamp(angleDeg + angleErr, actor.MinAimAngleDeg, actor.MaxAimAngleDeg);
            decision.PowerRatio = System.Math.Clamp(powerRatio + powerErr, 0.15f, 1.0f);
            return decision;
        }

        private static List<AnimalRobot> FindVisibleEnemies(AnimalRobot actor, WorldContext ctx)
        {
            var result = new List<AnimalRobot>();
            var robots = ctx.GetEntitiesOf<AnimalRobot>();
            for (int i = 0; i < robots.Count; i++)
            {
                var r = robots[i];
                if (!r.IsAlive || r.Id == actor.Id) continue;
                if (r.TeamId == actor.TeamId && actor.TeamId >= 0) continue;
                if (r.GetVisibilityFor(actor.TeamId) == VisibilityState.Hidden) continue;
                result.Add(r);
            }
            return result;
        }

        private static AnimalRobot SelectTarget(AnimalRobot actor, List<AnimalRobot> enemies, WorldContext ctx, AiDifficulty difficulty)
        {
            if (difficulty == AiDifficulty.Easy)
            {
                // Closest target
                AnimalRobot closest = enemies[0];
                float bestDist = Vec2f.Distance(actor.Position, closest.Position);
                for (int i = 1; i < enemies.Count; i++)
                {
                    float d = Vec2f.Distance(actor.Position, enemies[i].Position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        closest = enemies[i];
                    }
                }
                return closest;
            }

            // Normal / Tactical / Master: Focus fire low HP targets
            AnimalRobot chosen = enemies[0];
            float bestScore = float.MinValue;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                float hpRatio = e.Hp / MathF.Max(1f, e.MaxHp);
                float dist = Vec2f.Distance(actor.Position, e.Position);
                float score = (1f - hpRatio) * 120f - dist * 0.04f;
                if (difficulty == AiDifficulty.Master && e.IsSubmerged) score += 20f;
                if (score > bestScore)
                {
                    bestScore = score;
                    chosen = e;
                }
            }
            return chosen;
        }

        private static bool HasWeaponWithElement(AnimalRobot actor, ElementTag element, out WeaponSlotType slot)
        {
            for (int i = 0; i < actor.Definition.Weapons.Count; i++)
            {
                var w = actor.Definition.Weapons[i];
                if (w.Element == element && actor.WeaponCooldowns[(int)w.Slot] == 0)
                {
                    slot = w.Slot;
                    return true;
                }
            }
            slot = WeaponSlotType.Basic;
            return false;
        }

        public static void SolveBallisticShot(AnimalRobot actor, Vec2f target, WorldContext ctx, out float bestAngleDeg, out float bestPowerRatio)
        {
            float facing = target.X >= actor.Position.X ? 1f : -1f;
            float effWindAccel = ctx.Wind * ctx.Weather.WindMultiplier * 22f;
            float maxSpeed = actor.Definition.MaxLaunchSpeed;
            float minAngle = System.Math.Max(12f, actor.MinAimAngleDeg);
            float maxAngle = actor.MaxAimAngleDeg;

            bestAngleDeg = System.Math.Clamp(45f, minAngle, maxAngle);
            bestPowerRatio = 0.65f;
            float bestErr = float.MaxValue;

            // Lightweight coarse grid search over launch angles and powers
            for (float angle = minAngle; angle <= maxAngle; angle += 5f)
            {
                float worldAngle = facing >= 0f ? angle : (180f - angle);
                Vec2f dir = Vec2f.FromAngleDeg(worldAngle, 1f);

                for (float p = 0.2f; p <= 1.0f; p += 0.05f)
                {
                    Vec2f pos = actor.Position;
                    Vec2f vel = dir * (maxSpeed * p);
                    float dt = 0.06f;

                    for (int step = 0; step < 85; step++)
                    {
                        vel = new Vec2f(vel.X + effWindAccel * dt, vel.Y + ctx.Gravity * dt);
                        pos = pos + vel * dt;

                        float err = Vec2f.Distance(pos, target);
                        if (err < bestErr)
                        {
                            bestErr = err;
                            bestAngleDeg = angle;
                            bestPowerRatio = p;
                        }
                        if (pos.Y > ctx.Terrain.AbyssY || pos.X < 0f || pos.X > ctx.Terrain.Width) break;
                    }
                }
            }
        }
    }
}

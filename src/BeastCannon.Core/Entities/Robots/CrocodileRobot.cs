using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Amphibious ambush grappler. BiteAndThrow() activates only when adjacent to an IGrabbable
    /// target within GrabRange (46f), grabbing and thrashing it, inflicting BiteDamage (110),
    /// and throwing it at a deterministic RNG angle [25°..155°] and speed [280..560].
    /// </summary>
    public sealed class CrocodileRobot : AnimalRobot
    {
        public float GrabRange { get; }
        public float BiteDamage { get; }
        public float ThrowAngleMinDeg { get; }
        public float ThrowAngleMaxDeg { get; }
        public float ThrowSpeedMin { get; }
        public float ThrowSpeedMax { get; }
        public float SwingDurationSec { get; }

        public CrocodileRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            GrabRange = definition.GetParam("grabRange", 46f);
            BiteDamage = definition.GetParam("biteDamage", 110f);
            ThrowAngleMinDeg = definition.GetParam("throwAngleMin", 25f);
            ThrowAngleMaxDeg = definition.GetParam("throwAngleMax", 155f);
            ThrowSpeedMin = definition.GetParam("throwSpeedMin", 280f);
            ThrowSpeedMax = definition.GetParam("throwSpeedMax", 560f);
            SwingDurationSec = 0.65f;
        }

        public bool CanBiteAndThrow(WorldContext ctx)
        {
            return FindNearestGrabbableTarget(ctx) != null;
        }

        public bool BiteAndThrow(WorldContext ctx)
        {
            if (!IsAlive || IsGrabbed) return false;

            var targetEntity = FindNearestGrabbableTarget(ctx);
            if (targetEntity == null || !(targetEntity is IGrabbable grabbable))
            {
                return false;
            }

            // Grab & emit thrash/swing animation state
            grabbable.OnGrabbed(this);
            Motion.Locomotion = LocomotionMode.GrabThrash;
            EmitRoar("jaw_snap", ctx, 1.2f);

            // Inflict bite damage
            if (targetEntity is IDamageable dmgTarget)
            {
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = this,
                    Target = targetEntity,
                    BaseDamage = BiteDamage,
                    Type = DamageType.Bite
                }, ctx);
            }

            // Throw at RNG angle [25..155] and speed [280..560]
            float throwAngleDeg = ctx.Rng.Range(ThrowAngleMinDeg, ThrowAngleMaxDeg);
            float throwSpeed = ctx.Rng.Range(ThrowSpeedMin, ThrowSpeedMax);
            Vec2f throwVel = Vec2f.FromAngleDeg(throwAngleDeg, throwSpeed);

            grabbable.OnSwungAndThrown(throwVel, ctx);
            ctx.Publish(new EntityThrownEvent(Id, targetEntity.Id, throwAngleDeg, throwSpeed, throwVel, SwingDurationSec));
            return true;
        }

        private WorldEntity? FindNearestGrabbableTarget(WorldContext ctx)
        {
            WorldEntity? best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < ctx.Entities.Count; i++)
            {
                var entity = ctx.Entities[i];
                if (!entity.IsAlive || entity.Id == Id) continue;
                if (entity.TeamId == TeamId && TeamId >= 0) continue;
                if (!(entity is IGrabbable grabbable) || !grabbable.CanBeGrabbed) continue;

                float dist = Vec2f.Distance(Position, entity.Position);
                if (dist <= GrabRange && dist < bestDist)
                {
                    bestDist = dist;
                    best = entity;
                }
            }

            return best;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            if (BiteAndThrow(ctx))
            {
                return true;
            }
            EmitRoar("jaw_snap", ctx, 0.7f);
            return false;
        }
    }
}

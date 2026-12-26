using System;
using System.Collections.Generic;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Projectiles
{
    public sealed class Projectile : WorldEntity, ICollidable
    {
        public string OwnerId { get; }
        public string WeaponSlot { get; }
        public float Damage { get; set; }
        public float BlastRadius { get; set; }
        public BlastShape BlastShape { get; set; } = BlastShape.Circle;
        public ElementTag Element { get; set; } = ElementTag.Explosive;
        public float Knockback { get; set; } = 180f;
        public bool IsCritical { get; set; }
        /// <summary>Always true even when fired by camouflaged actors (Chameleon counterplay).</summary>
        public bool TrajectoryVisibleToAll { get; set; } = true;
        public float AgeSec { get; private set; }
        public float MaxLifetimeSec { get; set; } = 8f;
        public bool HasExploded { get; private set; }
        public List<Vec2f> TrajectoryPoints { get; } = new List<Vec2f>();

        public Projectile(
            string id,
            string ownerId,
            int teamId,
            Vec2f position,
            Vec2f initialVelocity,
            float damage,
            float blastRadius,
            BlastShape blastShape = BlastShape.Circle,
            ElementTag element = ElementTag.Explosive,
            string weaponSlot = "basic",
            float knockback = 180f,
            bool isCritical = false)
            : base(id, position, radius: 6f, teamId: teamId)
        {
            OwnerId = ownerId;
            WeaponSlot = weaponSlot;
            Velocity = initialVelocity;
            Damage = damage;
            BlastRadius = blastRadius;
            BlastShape = blastShape;
            Element = element;
            Knockback = knockback;
            IsCritical = isCritical;
            TrajectoryVisibleToAll = true;
            TrajectoryPoints.Add(position);
        }

        public Bounds2D GetBounds() => Bounds2D.FromCenterRadius(Position, Radius);

        public void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx)
        {
            if (!IsAlive || HasExploded) return;
            if (other.Id == OwnerId && AgeSec < 0.16f) return;
            if (other is Projectile) return;
            Detonate(ctx);
        }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive || HasExploded || dt <= 0f) return;

            AgeSec += dt;
            if (AgeSec >= MaxLifetimeSec)
            {
                IsAlive = false;
                return;
            }

            float effectiveWind = ctx.Wind * ctx.Weather.WindMultiplier;
            float windAccel = effectiveWind * 22f;
            Velocity = new Vec2f(Velocity.X + windAccel * dt, Velocity.Y + ctx.Gravity * dt);

            Vec2f nextPos = Position + Velocity * dt;

            // Sub-step to prevent tunneling
            int steps = System.Math.Max(1, (int)MathF.Ceiling(Vec2f.Distance(Position, nextPos) / 6f));
            for (int s = 1; s <= steps; s++)
            {
                Vec2f sample = Vec2f.Lerp(Position, nextPos, (float)s / steps);

                if (sample.X < 0f || sample.X >= ctx.Terrain.Width || sample.Y > ctx.Terrain.AbyssY + 12f)
                {
                    Position = sample;
                    IsAlive = false;
                    return;
                }

                // Terrain impact
                if (sample.Y >= 0f && ctx.Terrain.IsSolid(sample.X, sample.Y))
                {
                    Position = sample;
                    Detonate(ctx);
                    return;
                }

                // Direct entity impact
                for (int i = 0; i < ctx.Entities.Count; i++)
                {
                    var e = ctx.Entities[i];
                    if (!e.IsAlive || e.Id == Id || e is Projectile) continue;
                    if (e.Id == OwnerId && AgeSec < 0.16f) continue;
                    if (e is Environment.BushObject) continue;

                    float hitDist = e.Radius + Radius;
                    if (Vec2f.DistanceSquared(sample, e.Position) <= hitDist * hitDist)
                    {
                        Position = sample;
                        Detonate(ctx);
                        return;
                    }
                }
            }

            Position = nextPos;
            FacingAngleDeg = Vec2f.ToAngleDeg(Velocity);
            if (TrajectoryPoints.Count < 400)
            {
                TrajectoryPoints.Add(Position);
            }

            // Water surface elemental interaction
            if (ctx.Water.TryGetSurfaceY(Position.X, out float surfY) && Position.Y >= surfY)
            {
                if (Element == ElementTag.Electric || Element == ElementTag.Water)
                {
                    Detonate(ctx);
                    return;
                }
                ctx.Water.AddSplash(Position.X, 45f, ctx, Id);
            }
        }

        public void Detonate(WorldContext ctx)
        {
            if (HasExploded) return;
            HasExploded = true;
            IsAlive = false;

            DamageType dmgType = Element switch
            {
                ElementTag.Fire => DamageType.Fire,
                ElementTag.Electric => DamageType.Electric,
                ElementTag.Kinetic => DamageType.Kinetic,
                _ => DamageType.Explosive
            };

            ctx.Publish(new ExplosionEvent(
                Position.X,
                Position.Y,
                BlastRadius,
                BlastShape,
                Damage,
                OwnerId,
                Element,
                Knockback,
                dmgType,
                IsCritical));
        }
    }
}

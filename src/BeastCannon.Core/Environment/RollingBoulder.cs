using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Environment
{
    /// <summary>
    /// Cliffside rolling boulder that reacts to GroundTremorEvent and terrain undermining,
    /// accelerates down slopes, crushes entities, and creates water splashes.
    /// </summary>
    public sealed class RollingBoulder : WorldEntity, ICollidable, IShakable, IDamageable
    {
        public float Hp { get; private set; } = 320f;
        public float MaxHp { get; } = 320f;
        public float CrushDamageBase { get; set; } = 75f;
        public float SpinAngleDeg { get; private set; }
        public bool IsRolling { get; private set; }
        public bool HasSplashed { get; private set; }
        public int LastTremorShiftCount { get; private set; }

        public RollingBoulder(string id, Vec2f position, float radius = 22f)
            : base(id, position, radius, teamId: -1)
        {
        }

        public Bounds2D GetBounds() => Bounds2D.FromCenterRadius(Position, Radius);

        public void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx)
        {
            if (!IsAlive) return;
            float dx = ctx.Rng.Range(tremor.ShiftMin, tremor.ShiftMax);
            Position = new Vec2f(System.Math.Clamp(Position.X + dx, Radius, ctx.Terrain.Width - Radius), Position.Y);
            LastTremorShiftCount++;
            Velocity = new Vec2f(Velocity.X + dx * 18f, Velocity.Y);
            var support = ctx.Terrain.SampleSupport(Position, Radius);
            if (!support.IsGrounded || support.SlopeDeg > 14f)
            {
                IsRolling = true;
            }
        }

        public void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsAlive) return;
            Hp = MathF.Max(0f, Hp - dmg.FinalDamage);
            if (Hp <= 0f)
            {
                IsAlive = false;
            }
        }

        public void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx)
        {
            if (!IsAlive || !other.IsAlive) return;
            float speed = Velocity.Length;
            if (speed < 35f && !IsRolling) return;

            if (other is IDamageable dmgTarget)
            {
                float dmg = CrushDamageBase + speed * 0.25f;
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = this,
                    Target = other,
                    BaseDamage = dmg,
                    Type = DamageType.Crush
                }, ctx);
            }

            Vec2f pushDir = (other.Position - Position).Normalized();
            if (pushDir.LengthSquared < 0.01f) pushDir = new Vec2f(Velocity.X >= 0f ? 1f : -1f, -0.3f).Normalized();
            other.ApplyImpulse(pushDir * MathF.Max(110f, speed * 0.65f));
        }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive || dt <= 0f) return;

            var support = ctx.Terrain.SampleSupport(Position, Radius);
            if (!support.IsGrounded)
            {
                IsRolling = true;
                Velocity = new Vec2f(Velocity.X, Velocity.Y + ctx.Gravity * dt);
            }
            else
            {
                Position = new Vec2f(Position.X, support.GroundY - Radius);
                // Slope acceleration along tangent
                float slopeSign = support.Normal.X >= 0f ? 1f : -1f;
                float slopeAccel = MathF.Sin(support.SlopeDeg * (MathF.PI / 180f)) * ctx.Gravity * 1.15f;

                if (support.SlopeDeg >= 10f)
                {
                    Velocity = new Vec2f(Velocity.X + slopeSign * slopeAccel * dt, 0f);
                    IsRolling = true;
                }
                else
                {
                    float friction = ChunkedTerrain.GetRollingFrictionForMaterial(support.Material);
                    Velocity = new Vec2f(Velocity.X * MathF.Pow(friction, dt * 60f), 0f);
                    if (MathF.Abs(Velocity.X) < 12f)
                    {
                        Velocity = Vec2f.Zero;
                        IsRolling = false;
                    }
                }
            }

            Position = new Vec2f(
                System.Math.Clamp(Position.X + Velocity.X * dt, Radius, ctx.Terrain.Width - Radius),
                Position.Y + Velocity.Y * dt);

            if (MathF.Abs(Velocity.X) > 2f)
            {
                SpinAngleDeg += (Velocity.X * dt / MathF.Max(1f, Radius)) * (180f / MathF.PI);
            }

            // Water splash interaction
            bool submerged = ctx.Water.IsSubmerged(Position, ctx.Terrain);
            if (submerged)
            {
                if (!HasSplashed || MathF.Abs(Velocity.Y) > 60f)
                {
                    HasSplashed = true;
                    ctx.Water.AddSplash(Position.X, MathF.Max(65f, Velocity.Length * 0.45f), ctx, Id);
                }
                Velocity = new Vec2f(Velocity.X * 0.88f, Velocity.Y * 0.82f);
            }
            else
            {
                HasSplashed = false;
            }

            if (Position.Y > ctx.Terrain.AbyssY + Radius)
            {
                IsAlive = false;
            }
        }
    }
}

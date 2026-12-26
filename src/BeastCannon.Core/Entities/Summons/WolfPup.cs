using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Summons
{
    /// <summary>
    /// Independent summon spawned by WolfRobot each turn (max 5 active).
    /// Moves gradually away from its owner each turn, bites & detonates on enemy contact,
    /// OR detonates in place at AgeTurns >= 5. Emits a real ExplosionEvent destroying ChunkedTerrain!
    /// </summary>
    public sealed class WolfPup : WorldEntity, ICollidable, IDamageable, IShakable, ITurnReactive
    {
        public string OwnerId { get; }
        public float Hp { get; private set; } = 60f;
        public float MaxHp { get; } = 60f;
        public int AgeTurns { get; private set; }
        public int MaxTurns { get; } = 5;
        public float StepDistance { get; } = 28f;
        public float CraterRadius { get; } = 34f;
        public float BiteDamage { get; } = 65f;
        public float ExplosionDamage { get; } = 35f;
        public bool HasDetonated { get; private set; }

        public WolfPup(string id, string ownerId, int teamId, Vec2f spawnPos, float radius = 14f)
            : base(id, spawnPos, radius, teamId)
        {
            OwnerId = ownerId;
        }

        public Bounds2D GetBounds() => Bounds2D.FromCenterRadius(Position, Radius);

        public void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            if (!IsAlive || HasDetonated) return;
            if (ev.ActivePlayerId != OwnerId) return;

            AgeTurns++;
            if (AgeTurns >= MaxTurns)
            {
                Detonate(ctx);
                return;
            }

            var owner = ctx.FindEntity(OwnerId);
            float dir = owner == null ? 1f : (Position.X >= owner.Position.X ? 1f : -1f);
            FacingAngleDeg = dir >= 0f ? 0f : 180f;

            ctx.Publish(new GaitStepEvent(Id, "wolf_pup", Position, AgeTurns * 0.5f, StepDistance, "trot"));
            MoveAwayFollowingTerrain(dir, StepDistance, ctx);
        }

        public void OnTurnEnded(TurnEvent ev, WorldContext ctx) { }

        public void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx)
        {
            if (!IsAlive || HasDetonated) return;
            float dx = ctx.Rng.Range(tremor.ShiftMin, tremor.ShiftMax);
            Position = new Vec2f(System.Math.Clamp(Position.X + dx, Radius, ctx.Terrain.Width - Radius), Position.Y);
            SnapOrFall(ctx);
        }

        public void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsAlive || HasDetonated) return;
            Hp = MathF.Max(0f, Hp - dmg.FinalDamage);
            if (Hp <= 0f)
            {
                Detonate(ctx);
            }
        }

        public void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx)
        {
            if (!IsAlive || HasDetonated || !other.IsAlive) return;
            if (other.Id == OwnerId || other is WolfPup || other is Projectiles.Projectile) return;
            if (other.TeamId == TeamId && TeamId >= 0) return;
            if (other is IDamageable dmgTarget)
            {
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = this,
                    Target = other,
                    BaseDamage = BiteDamage,
                    Type = DamageType.Bite
                }, ctx);
                Detonate(ctx);
            }
        }

        private void MoveAwayFollowingTerrain(float dir, float dist, WorldContext ctx)
        {
            float targetX = System.Math.Clamp(Position.X + dir * dist, Radius, ctx.Terrain.Width - Radius);
            float step = dir >= 0f ? 2f : -2f;
            float curX = Position.X;

            while (MathF.Abs(targetX - curX) > 0.5f)
            {
                float nextX = MathF.Abs(targetX - curX) < 2f ? targetX : curX + step;
                var support = ctx.Terrain.SampleSupport(new Vec2f(nextX, Position.Y), Radius);
                if (support.IsGrounded && support.GroundY - (Position.Y + Radius) < -24f)
                {
                    // Wall too steep to climb
                    break;
                }
                curX = nextX;
                if (support.IsGrounded)
                {
                    Position = new Vec2f(curX, support.GroundY - Radius);
                }
                else
                {
                    Position = new Vec2f(curX, Position.Y);
                }

                // Check contact against enemies mid-stride
                for (int i = 0; i < ctx.Entities.Count; i++)
                {
                    var e = ctx.Entities[i];
                    if (!e.IsAlive || e.Id == Id || e.Id == OwnerId || e is WolfPup || e is Projectiles.Projectile || e is Environment.BushObject) continue;
                    if (e.TeamId == TeamId && TeamId >= 0) continue;
                    if (Vec2f.Distance(Position, e.Position) <= Radius + e.Radius + 4f && e is IDamageable dmgTarget)
                    {
                        dmgTarget.ReceiveDamage(new DamageContext
                        {
                            Source = this,
                            Target = e,
                            BaseDamage = BiteDamage,
                            Type = DamageType.Bite
                        }, ctx);
                        Detonate(ctx);
                        return;
                    }
                }
            }
        }

        private void SnapOrFall(WorldContext ctx)
        {
            var support = ctx.Terrain.SampleSupport(Position, Radius);
            if (support.IsGrounded)
            {
                Position = new Vec2f(Position.X, support.GroundY - Radius);
            }
        }

        public void Detonate(WorldContext ctx)
        {
            if (HasDetonated) return;
            HasDetonated = true;
            IsAlive = false;

            ctx.Publish(new ExplosionEvent(
                Position.X,
                Position.Y,
                CraterRadius,
                BlastShape.Circle,
                ExplosionDamage,
                OwnerId,
                ElementTag.Explosive,
                knockback: 145f,
                damageType: DamageType.Explosive));
        }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive || HasDetonated || dt <= 0f) return;

            var support = ctx.Terrain.SampleSupport(Position, Radius);
            if (!support.IsGrounded)
            {
                Velocity = new Vec2f(Velocity.X, Velocity.Y + ctx.Gravity * dt);
                Position = new Vec2f(
                    System.Math.Clamp(Position.X + Velocity.X * dt, Radius, ctx.Terrain.Width - Radius),
                    Position.Y + Velocity.Y * dt);
                var after = ctx.Terrain.SampleSupport(Position, Radius);
                if (after.IsGrounded)
                {
                    Position = new Vec2f(Position.X, after.GroundY - Radius);
                    Velocity = Vec2f.Zero;
                }
            }
            else
            {
                Position = new Vec2f(Position.X, support.GroundY - Radius);
                Velocity = new Vec2f(Velocity.X * 0.8f, 0f);
            }

            if (Position.Y > ctx.Terrain.AbyssY + Radius)
            {
                IsAlive = false;
            }
        }
    }
}

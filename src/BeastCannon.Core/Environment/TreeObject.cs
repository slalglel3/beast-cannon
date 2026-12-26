using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Environment
{
    /// <summary>
    /// Destructible tree that provides cover, can topple on tremor/damage, and burns/smokes when hit by fire.
    /// </summary>
    public sealed class TreeObject : WorldEntity, IDamageable, IShakable, ICollidable, ITurnReactive
    {
        public float Hp { get; private set; } = 140f;
        public float MaxHp { get; } = 140f;
        public float TrunkHeight { get; set; } = 82f;
        public bool IsToppled { get; private set; }
        public float ToppleAngleDeg { get; private set; }
        public bool IsBurning { get; private set; }
        public bool EmitsSmoke { get; private set; }
        public int BurnTurnsRemaining { get; private set; }

        public TreeObject(string id, Vec2f position, float radius = 24f, float trunkHeight = 82f)
            : base(id, position, radius, teamId: -1)
        {
            TrunkHeight = trunkHeight;
        }

        public Bounds2D GetBounds()
        {
            if (IsToppled)
            {
                return Bounds2D.FromCenterSize(new Vec2f(Position.X + MathF.Sign(ToppleAngleDeg) * TrunkHeight * 0.35f, Position.Y), TrunkHeight * 0.8f, Radius * 1.1f);
            }
            return new Bounds2D(Position.X - Radius, Position.Y - TrunkHeight, Position.X + Radius, Position.Y + 8f);
        }

        public void Ignite(int turns = 3)
        {
            IsBurning = true;
            EmitsSmoke = true;
            BurnTurnsRemaining = System.Math.Max(BurnTurnsRemaining, turns);
        }

        public void Extinguish()
        {
            IsBurning = false;
            EmitsSmoke = false;
            BurnTurnsRemaining = 0;
        }

        public void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx)
        {
            if (!IsAlive || IsToppled) return;
            float dx = ctx.Rng.Range(tremor.ShiftMin, tremor.ShiftMax);
            Position = new Vec2f(Position.X + dx, Position.Y);
            var support = ctx.Terrain.SampleSupport(Position, Radius * 0.6f);
            if (!support.IsGrounded || support.SlopeDeg > 36f)
            {
                Topple(tremor.Origin.X <= Position.X ? 1f : -1f);
            }
        }

        public void Topple(float dirSign)
        {
            if (IsToppled) return;
            IsToppled = true;
            ToppleAngleDeg = dirSign >= 0f ? 85f : -85f;
        }

        public void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsAlive) return;
            Hp = MathF.Max(0f, Hp - dmg.FinalDamage);
            if (dmg.Type == DamageType.Fire)
            {
                Ignite(3);
            }
            if (Hp <= MaxHp * 0.5f && !IsToppled)
            {
                float dir = dmg.Source != null && dmg.Source.Position.X > Position.X ? -1f : 1f;
                Topple(dir);
            }
            if (Hp <= 0f)
            {
                IsAlive = false;
            }
        }

        public void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx)
        {
            // Acts as solid cover / blocks horizontal pass-through gently
            if (IsBurning && other is IStatusAffectable statusTarget && !statusTarget.HasStatus<Status.BurnStatus>())
            {
                statusTarget.AddStatus(new Status.BurnStatus(2, 20f, Id));
            }
        }

        public void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            if (!IsAlive || !IsBurning) return;
            if (ctx.Weather.ExtinguishesFires)
            {
                Extinguish();
                return;
            }
            BurnTurnsRemaining--;
            Hp = MathF.Max(0f, Hp - 22f);
            if (Hp <= 0f) IsAlive = false;
            if (BurnTurnsRemaining <= 0) Extinguish();
        }

        public void OnTurnEnded(TurnEvent ev, WorldContext ctx) { }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive) return;
            var support = ctx.Terrain.SampleSupport(Position, Radius * 0.5f);
            if (support.IsGrounded)
            {
                Position = new Vec2f(Position.X, support.GroundY);
            }
            else if (!IsToppled)
            {
                Topple(1f);
            }
        }
    }
}

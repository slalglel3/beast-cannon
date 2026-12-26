using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Environment
{
    /// <summary>
    /// Stealth cover bush. Entities inside gain semi-hidden stealth; fire ignites and removes stealth.
    /// Water/rain extinguishes burning bushes.
    /// </summary>
    public sealed class BushObject : WorldEntity, IDamageable, ITurnReactive
    {
        public float Hp { get; private set; } = 60f;
        public float MaxHp { get; } = 60f;
        public bool IsBurning { get; private set; }
        public int BurnTurnsRemaining { get; private set; }
        public bool ProvidesStealth => IsAlive && !IsBurning;

        public BushObject(string id, Vec2f position, float radius = 32f)
            : base(id, position, radius, teamId: -1)
        {
        }

        public void Ignite(int turns = 2)
        {
            if (!IsAlive) return;
            IsBurning = true;
            BurnTurnsRemaining = System.Math.Max(BurnTurnsRemaining, turns);
        }

        public void Extinguish()
        {
            IsBurning = false;
            BurnTurnsRemaining = 0;
        }

        public bool ContainsEntity(WorldEntity entity)
        {
            if (!IsAlive) return false;
            return Vec2f.Distance(Position, entity.Position) <= Radius + entity.Radius * 0.4f;
        }

        public void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsAlive) return;
            Hp = MathF.Max(0f, Hp - dmg.FinalDamage);
            if (dmg.Type == DamageType.Fire)
            {
                Ignite(2);
            }
            if (Hp <= 0f)
            {
                IsAlive = false;
                IsBurning = false;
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

            // Burn entities hiding inside
            for (int i = 0; i < ctx.Entities.Count; i++)
            {
                var entity = ctx.Entities[i];
                if (!entity.IsAlive || entity.Id == Id) continue;
                if (ContainsEntity(entity) && entity is IStatusAffectable statusTarget)
                {
                    statusTarget.AddStatus(new BurnStatus(2, 25f, Id));
                }
            }

            BurnTurnsRemaining--;
            Hp = MathF.Max(0f, Hp - 20f);
            if (Hp <= 0f) IsAlive = false;
            if (BurnTurnsRemaining <= 0) Extinguish();
        }

        public void OnTurnEnded(TurnEvent ev, WorldContext ctx) { }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive) return;
            if (IsBurning && ctx.Weather.ExtinguishesFires)
            {
                Extinguish();
            }
        }
    }
}

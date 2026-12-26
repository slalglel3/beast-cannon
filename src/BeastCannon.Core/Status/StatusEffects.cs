using System;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Status
{
    public enum HudStatusIndicator
    {
        None = 0,
        BleedAlert = 1,
        BurnAlert = 2,
        SubmergeAlert = 3,
        ElectricAlert = 4,
        ShieldAlert = 5,
        PowerUpAlert = 6,
        StealthIcon = 7,
        DryLandAlert = 8,
        SurfaceWarning = 9
    }

    public abstract class StatusEffect
    {
        public abstract string StatusId { get; }
        public int RemainingTurns { get; set; }
        public string SourceId { get; set; } = string.Empty;

        /// <summary>STRICT ALL-AGES POLICY: Mechanical robots never emit red blood droplets.</summary>
        public virtual bool HasVisualBlood => false;
        public virtual HudStatusIndicator HudIndicator => HudStatusIndicator.None;
        public bool IsExpired => RemainingTurns <= 0;

        protected StatusEffect(int durationTurns, string sourceId = "")
        {
            RemainingTurns = durationTurns;
            SourceId = sourceId;
        }

        public virtual void OnApplied(WorldEntity target, WorldContext ctx) { }
        public virtual void OnTurnStart(WorldEntity target, WorldContext ctx) { }
        public virtual void OnTurnEnd(WorldEntity target, WorldContext ctx)
        {
            RemainingTurns = System.Math.Max(0, RemainingTurns - 1);
        }
        public virtual void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx) { }
        public virtual void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx) { }
    }

    /// <summary>
    /// Shark's signature mechanical leak / bleed status effect.
    /// STRICTLY BLOODLESS (HasVisualBlood = false). Visualized ONLY via HUD BleedAlert badge & pulsing orb rim.
    /// Default: 3 ticks x 35 damage per tick.
    /// </summary>
    public sealed class BleedStatusEffect : StatusEffect
    {
        public override string StatusId => "bleed";
        public override bool HasVisualBlood => false;
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.BleedAlert;
        public float TickDamage { get; }

        public BleedStatusEffect(int turns = 3, float tickDamage = 35f, string sourceId = "")
            : base(turns, sourceId)
        {
            TickDamage = tickDamage;
        }

        public override void OnTurnStart(WorldEntity target, WorldContext ctx)
        {
            if (IsExpired || !target.IsAlive) return;
            if (target is IDamageable dmgTarget)
            {
                var source = ctx.FindEntity(SourceId);
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = source,
                    Target = target,
                    BaseDamage = TickDamage,
                    Type = DamageType.Bleed
                }, ctx);
            }
            RemainingTurns = System.Math.Max(0, RemainingTurns - 1);
        }

        public override void OnTurnEnd(WorldEntity target, WorldContext ctx)
        {
            // Duration decrements on tick inside OnTurnStart so exactly `turns` ticks deal damage.
        }
    }

    public sealed class StealthStatus : StatusEffect
    {
        public override string StatusId => "stealth";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.StealthIcon;
        public bool IsFullCamouflage { get; set; }

        public StealthStatus(int turns = 1, bool isFullCamouflage = true, string sourceId = "")
            : base(turns, sourceId)
        {
            IsFullCamouflage = isFullCamouflage;
        }
    }

    public sealed class BurnStatus : StatusEffect
    {
        public override string StatusId => "burn";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.BurnAlert;
        public float TickDamage { get; }

        public BurnStatus(int turns = 2, float tickDamage = 30f, string sourceId = "")
            : base(turns, sourceId)
        {
            TickDamage = tickDamage;
        }

        public override void OnTurnStart(WorldEntity target, WorldContext ctx)
        {
            if (IsExpired || !target.IsAlive) return;
            if (target is IDamageable dmgTarget)
            {
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = ctx.FindEntity(SourceId),
                    Target = target,
                    BaseDamage = TickDamage,
                    Type = DamageType.Fire
                }, ctx);
            }
            RemainingTurns = System.Math.Max(0, RemainingTurns - 1);
        }

        public override void OnTurnEnd(WorldEntity target, WorldContext ctx) { }
    }

    public sealed class SubmergeStatus : StatusEffect
    {
        public override string StatusId => "submerge";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.SubmergeAlert;
        public float PercentMaxHpDamage { get; }

        public SubmergeStatus(int turns = 1, float percentMaxHpDamage = 0.08f, string sourceId = "")
            : base(turns, sourceId)
        {
            PercentMaxHpDamage = percentMaxHpDamage;
        }

        public override void OnTurnEnd(WorldEntity target, WorldContext ctx)
        {
            if (target is IDamageable dmgTarget && target.IsAlive)
            {
                float dmg = dmgTarget.MaxHp * PercentMaxHpDamage;
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = null,
                    Target = target,
                    BaseDamage = dmg,
                    Type = DamageType.Submerge
                }, ctx);
            }
            RemainingTurns = System.Math.Max(0, RemainingTurns - 1);
        }
    }

    public sealed class ElectricShockStatus : StatusEffect
    {
        public override string StatusId => "electric_shock";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.ElectricAlert;
        public float IncomingMultiplier { get; }

        public ElectricShockStatus(int turns = 1, float incomingMultiplier = 1.15f, string sourceId = "")
            : base(turns, sourceId)
        {
            IncomingMultiplier = incomingMultiplier;
        }

        public override void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsExpired)
            {
                dmg.Multiplier *= IncomingMultiplier;
            }
        }
    }

    public sealed class ShieldStatus : StatusEffect
    {
        public override string StatusId => "shield";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.ShieldAlert;
        public float IncomingMultiplier { get; }

        public ShieldStatus(int turns = 1, float incomingMultiplier = 0.55f, string sourceId = "")
            : base(turns, sourceId)
        {
            IncomingMultiplier = incomingMultiplier;
        }

        public override void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsExpired)
            {
                dmg.Multiplier *= IncomingMultiplier;
            }
        }
    }

    public sealed class PowerUpStatus : StatusEffect
    {
        public override string StatusId => "power_up";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.PowerUpAlert;
        public float OutgoingMultiplier { get; }

        public PowerUpStatus(int turns = 1, float outgoingMultiplier = 1.30f, string sourceId = "")
            : base(turns, sourceId)
        {
            OutgoingMultiplier = outgoingMultiplier;
        }

        public override void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsExpired)
            {
                dmg.Multiplier *= OutgoingMultiplier;
            }
        }
    }

    public sealed class DryLandStatus : StatusEffect
    {
        public override string StatusId => "dry_land";
        public override HudStatusIndicator HudIndicator => HudStatusIndicator.DryLandAlert;
        public float TickDamage { get; }

        public DryLandStatus(int turns = 1, float tickDamage = 45f, string sourceId = "")
            : base(turns, sourceId)
        {
            TickDamage = tickDamage;
        }

        public override void OnTurnEnd(WorldEntity target, WorldContext ctx)
        {
            if (target is IDamageable dmgTarget && target.IsAlive)
            {
                dmgTarget.ReceiveDamage(new DamageContext
                {
                    Source = null,
                    Target = target,
                    BaseDamage = TickDamage,
                    Type = DamageType.DryLand
                }, ctx);
            }
            RemainingTurns = System.Math.Max(0, RemainingTurns - 1);
        }
    }
}

using System;
using System.Collections.Generic;
using BeastCannon.Core.Status;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Match
{
    public enum DamageType
    {
        Kinetic = 0,
        Explosive = 1,
        Bite = 2,
        Ram = 3,
        Fall = 4,
        Suffocation = 5,
        Bleed = 6,
        Electric = 7,
        Fire = 8,
        Submerge = 9,
        DryLand = 10,
        Crush = 11
    }

    public sealed class DamageContext
    {
        public WorldEntity? Source { get; set; }
        public WorldEntity? Target { get; set; }
        public float BaseDamage { get; set; }
        public DamageType Type { get; set; } = DamageType.Kinetic;
        public bool IsCritical { get; set; }
        public float Multiplier { get; set; } = 1f;
        public List<StatusEffect> OnHitStatuses { get; } = new List<StatusEffect>();
        public float FinalDamage => MathF.Max(0f, BaseDamage * Multiplier);
    }
}

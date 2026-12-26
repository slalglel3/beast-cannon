using System.Collections.Generic;
using BeastCannon.Core.Terrain;

namespace BeastCannon.Core.Entities.Robots
{
    public enum HabitatType
    {
        Land = 0,
        Amphibious = 1,
        Aquatic = 2,
        Aerial = 3,
        Subterranean = 4
    }

    public enum WeaponSlotType
    {
        Basic = 0,
        Special = 1,
        Ultimate = 2
    }

    public sealed class WeaponConfig
    {
        public string Id { get; set; } = "basic";
        public string DisplayName { get; set; } = "Basic Cannon";
        public WeaponSlotType Slot { get; set; } = WeaponSlotType.Basic;
        public float Damage { get; set; } = 140f;
        public float BlastRadius { get; set; } = 36f;
        public BlastShape BlastShape { get; set; } = BlastShape.Circle;
        public ElementTag Element { get; set; } = ElementTag.Explosive;
        public float ProjectileSpeedScale { get; set; } = 1f;
        public float Knockback { get; set; } = 180f;
        public int CooldownTurns { get; set; } = 0;
        public int ProjectileCount { get; set; } = 1;
        public float SpreadDeg { get; set; } = 0f;
        public bool RequiresFullGauge { get; set; } = false;
    }

    public sealed class RobotDefinition
    {
        public string Id { get; set; } = "lion";
        public string DisplayName { get; set; } = "Lion";
        public string Role { get; set; } = "All-Rounder";
        public HabitatType Habitat { get; set; } = HabitatType.Land;
        public float MaxHp { get; set; } = 1000f;
        public float MaxFuel { get; set; } = 120f;
        public float MoveSpeed { get; set; } = 95f;
        public float FuelPerPx { get; set; } = 0.65f;
        public float MinAimAngleDeg { get; set; } = -15f;
        public float MaxAimAngleDeg { get; set; } = 68f;
        public float MaxSlopeDeg { get; set; } = 48f;
        public float StepClimbHeight { get; set; } = 16f;
        public float SlopeFuelPenalty { get; set; } = 1.0f;
        public float Radius { get; set; } = 22f;
        public float MaxLaunchSpeed { get; set; } = 820f;
        public string PassiveSummary { get; set; } = string.Empty;
        public string RoarEventName { get; set; } = "roar";
        public float RoarIntervalSec { get; set; } = 7.5f;
        public float RoarDurationSec { get; set; } = 0.9f;
        public List<WeaponConfig> Weapons { get; set; } = new List<WeaponConfig>();
        public Dictionary<string, float> Parameters { get; set; } = new Dictionary<string, float>();

        public float GetParam(string key, float defaultValue)
        {
            return Parameters.TryGetValue(key, out float value) ? value : defaultValue;
        }

        public WeaponConfig GetWeapon(WeaponSlotType slot)
        {
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (Weapons[i].Slot == slot) return Weapons[i];
            }
            return Weapons.Count > 0 ? Weapons[0] : new WeaponConfig();
        }
    }
}

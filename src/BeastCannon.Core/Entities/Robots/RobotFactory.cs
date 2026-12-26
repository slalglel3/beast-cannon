using System;
using System.Collections.Generic;
using BeastCannon.Core.Math;
using BeastCannon.Core.Terrain;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Pure factory pattern constructing the concrete AnimalRobot subclass from a RobotDefinition
    /// or species ID string. Keeps WorldContext 100% free of concrete subclass checks.
    /// </summary>
    public static class RobotFactory
    {
        private static readonly string[] AllSpecies =
        {
            "lion", "giraffe", "elephant", "turtle", "chameleon", "leopard",
            "eagle", "rhinoceros", "crocodile", "wolf", "mole", "shark"
        };

        public static IReadOnlyList<string> GetAllSpeciesIds() => AllSpecies;

        public static AnimalRobot Create(
            string id,
            RobotDefinition definition,
            Vec2f spawnPos,
            int teamId,
            string playerName = "")
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            string key = (definition.Id ?? string.Empty).Trim().ToLowerInvariant();

            switch (key)
            {
                case "lion": return new LionRobot(id, definition, spawnPos, teamId, playerName);
                case "giraffe": return new GiraffeRobot(id, definition, spawnPos, teamId, playerName);
                case "elephant": return new ElephantRobot(id, definition, spawnPos, teamId, playerName);
                case "turtle": return new TurtleRobot(id, definition, spawnPos, teamId, playerName);
                case "chameleon": return new ChameleonRobot(id, definition, spawnPos, teamId, playerName);
                case "leopard": return new LeopardRobot(id, definition, spawnPos, teamId, playerName);
                case "eagle": return new EagleRobot(id, definition, spawnPos, teamId, playerName);
                case "rhinoceros":
                case "rhino": return new RhinocerosRobot(id, definition, spawnPos, teamId, playerName);
                case "crocodile":
                case "croc": return new CrocodileRobot(id, definition, spawnPos, teamId, playerName);
                case "wolf": return new WolfRobot(id, definition, spawnPos, teamId, playerName);
                case "mole": return new MoleRobot(id, definition, spawnPos, teamId, playerName);
                case "shark": return new SharkRobot(id, definition, spawnPos, teamId, playerName);
                default:
                    throw new ArgumentException($"Unknown robot species id: '{definition.Id}'", nameof(definition));
            }
        }

        public static AnimalRobot CreateByType(
            string id,
            string speciesId,
            Vec2f spawnPos,
            int teamId,
            string playerName = "")
        {
            var def = CreateDefaultDefinition(speciesId);
            return Create(id, def, spawnPos, teamId, playerName);
        }

        public static RobotDefinition CreateDefaultDefinition(string speciesId)
        {
            string key = (speciesId ?? string.Empty).Trim().ToLowerInvariant();
            switch (key)
            {
                case "lion":
                    return new RobotDefinition
                    {
                        Id = "lion", DisplayName = "Lion", Role = "All-Rounder Leader", Habitat = HabitatType.Land,
                        MaxHp = 1000f, MaxFuel = 120f, MoveSpeed = 100f, FuelPerPx = 0.65f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 68f, MaxSlopeDeg = 48f, StepClimbHeight = 18f, SlopeFuelPenalty = 1.0f,
                        Radius = 24f, MaxLaunchSpeed = 820f, RoarEventName = "lion_roar", RoarIntervalSec = 7.0f, RoarDurationSec = 0.95f,
                        Parameters = new Dictionary<string, float> { { "critChance", 0.20f }, { "critMultiplier", 2.0f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "solar_shell", DisplayName = "Solar Shell", Slot = WeaponSlotType.Basic, Damage = 145f, BlastRadius = 36f, Element = ElementTag.Explosive, Knockback = 185f },
                            new WeaponConfig { Id = "ember_fang", DisplayName = "Ember Fang", Slot = WeaponSlotType.Special, Damage = 165f, BlastRadius = 44f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Fire, ProjectileSpeedScale = 1.05f, Knockback = 210f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "king_roar_barrage", DisplayName = "King's Roar Barrage", Slot = WeaponSlotType.Ultimate, Damage = 115f, BlastRadius = 40f, Element = ElementTag.Fire, ProjectileSpeedScale = 1.1f, Knockback = 240f, ProjectileCount = 3, SpreadDeg = 6f, RequiresFullGauge = true }
                        }
                    };

                case "giraffe":
                    return new RobotDefinition
                    {
                        Id = "giraffe", DisplayName = "Giraffe", Role = "High-Angle Sniper", Habitat = HabitatType.Land,
                        MaxHp = 920f, MaxFuel = 125f, MoveSpeed = 95f, FuelPerPx = 0.60f,
                        MinAimAngleDeg = -10f, MaxAimAngleDeg = 88f, MaxSlopeDeg = 70f, StepClimbHeight = 34f, SlopeFuelPenalty = 0.25f,
                        Radius = 24f, MaxLaunchSpeed = 900f, RoarEventName = "giraffe_hum", RoarIntervalSec = 9.5f, RoarDurationSec = 0.85f,
                        Parameters = new Dictionary<string, float> { { "maxAimAngleDeg", 88f }, { "maxSlopeDeg", 70f }, { "slopeFuelPenalty", 0.25f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "rail_bolt", DisplayName = "Rail Bolt", Slot = WeaponSlotType.Basic, Damage = 140f, BlastRadius = 30f, Element = ElementTag.Kinetic, ProjectileSpeedScale = 1.12f, Knockback = 150f },
                            new WeaponConfig { Id = "sky_drop_round", DisplayName = "Sky-Drop Round", Slot = WeaponSlotType.Special, Damage = 175f, BlastRadius = 42f, BlastShape = BlastShape.EllipseTall, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.18f, Knockback = 190f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "zenith_salvo", DisplayName = "Zenith Twin Salvo", Slot = WeaponSlotType.Ultimate, Damage = 150f, BlastRadius = 38f, BlastShape = BlastShape.EllipseTall, Element = ElementTag.Pierce, ProjectileSpeedScale = 1.25f, Knockback = 220f, ProjectileCount = 2, SpreadDeg = 4f, RequiresFullGauge = true }
                        }
                    };

                case "elephant":
                    return new RobotDefinition
                    {
                        Id = "elephant", DisplayName = "Elephant", Role = "Heavy Seismic Bruiser", Habitat = HabitatType.Land,
                        MaxHp = 1200f, MaxFuel = 110f, MoveSpeed = 72f, FuelPerPx = 0.78f,
                        MinAimAngleDeg = -12f, MaxAimAngleDeg = 64f, MaxSlopeDeg = 42f, StepClimbHeight = 16f, SlopeFuelPenalty = 1.15f,
                        Radius = 28f, MaxLaunchSpeed = 780f, RoarEventName = "elephant_trumpet", RoarIntervalSec = 8.0f, RoarDurationSec = 1.1f,
                        Parameters = new Dictionary<string, float> { { "tremorRadius", 180f }, { "tremorShiftMin", -3f }, { "tremorShiftMax", 3f }, { "stepDistance", 12f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "heavy_mortar", DisplayName = "Heavy Mortar", Slot = WeaponSlotType.Basic, Damage = 155f, BlastRadius = 46f, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.96f, Knockback = 235f },
                            new WeaponConfig { Id = "geyser_spray", DisplayName = "Trunk Geyser", Slot = WeaponSlotType.Special, Damage = 125f, BlastRadius = 54f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Water, ProjectileSpeedScale = 0.95f, Knockback = 260f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "quake_barrage", DisplayName = "Seismic Collapse", Slot = WeaponSlotType.Ultimate, Damage = 230f, BlastRadius = 66f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.92f, Knockback = 320f, RequiresFullGauge = true }
                        }
                    };

                case "turtle":
                    return new RobotDefinition
                    {
                        Id = "turtle", DisplayName = "Turtle", Role = "Fortress Tank", Habitat = HabitatType.Amphibious,
                        MaxHp = 1150f, MaxFuel = 100f, MoveSpeed = 68f, FuelPerPx = 0.72f,
                        MinAimAngleDeg = -12f, MaxAimAngleDeg = 66f, MaxSlopeDeg = 44f, StepClimbHeight = 15f, SlopeFuelPenalty = 1.05f,
                        Radius = 24f, MaxLaunchSpeed = 790f, RoarEventName = "turtle_hiss", RoarIntervalSec = 10.5f, RoarDurationSec = 0.7f,
                        Parameters = new Dictionary<string, float> { { "defenseIncomingMultiplier", 0.35f }, { "defenseSpeedScale", 0.45f }, { "defenseMaxFuelScale", 0.50f }, { "defenseMaxSlopeDeg", 22f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "shell_shot", DisplayName = "Shell Cannon", Slot = WeaponSlotType.Basic, Damage = 135f, BlastRadius = 38f, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.98f, Knockback = 180f },
                            new WeaponConfig { Id = "tidal_lob", DisplayName = "Tidal Lob", Slot = WeaponSlotType.Special, Damage = 145f, BlastRadius = 48f, Element = ElementTag.Water, ProjectileSpeedScale = 0.96f, Knockback = 220f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "bastion_pulse", DisplayName = "Bastion Pulse", Slot = WeaponSlotType.Ultimate, Damage = 195f, BlastRadius = 60f, Element = ElementTag.Explosive, Knockback = 290f, RequiresFullGauge = true }
                        }
                    };

                case "chameleon":
                    return new RobotDefinition
                    {
                        Id = "chameleon", DisplayName = "Chameleon", Role = "Stealth Disruptor", Habitat = HabitatType.Land,
                        MaxHp = 850f, MaxFuel = 130f, MoveSpeed = 105f, FuelPerPx = 0.60f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 72f, MaxSlopeDeg = 52f, StepClimbHeight = 20f, SlopeFuelPenalty = 0.85f,
                        Radius = 22f, MaxLaunchSpeed = 840f, RoarEventName = "chameleon_click", RoarIntervalSec = 8.5f, RoarDurationSec = 0.65f,
                        Parameters = new Dictionary<string, float> { { "trajectoryAlwaysVisible", 1f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "prism_bolt", DisplayName = "Prism Bolt", Slot = WeaponSlotType.Basic, Damage = 135f, BlastRadius = 32f, Element = ElementTag.Electric, ProjectileSpeedScale = 1.08f, Knockback = 140f },
                            new WeaponConfig { Id = "arc_spark", DisplayName = "Optical Arc", Slot = WeaponSlotType.Special, Damage = 155f, BlastRadius = 44f, Element = ElementTag.Electric, ProjectileSpeedScale = 1.12f, Knockback = 165f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "mirage_storm", DisplayName = "Mirage Volt Storm", Slot = WeaponSlotType.Ultimate, Damage = 110f, BlastRadius = 38f, Element = ElementTag.Electric, ProjectileSpeedScale = 1.1f, Knockback = 180f, ProjectileCount = 3, SpreadDeg = 7f, RequiresFullGauge = true }
                        }
                    };

                case "leopard":
                    return new RobotDefinition
                    {
                        Id = "leopard", DisplayName = "Leopard", Role = "Agile Striker", Habitat = HabitatType.Land,
                        MaxHp = 880f, MaxFuel = 150f, MoveSpeed = 130f, FuelPerPx = 0.52f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 68f, MaxSlopeDeg = 55f, StepClimbHeight = 22f, SlopeFuelPenalty = 0.70f,
                        Radius = 22f, MaxLaunchSpeed = 830f, RoarEventName = "leopard_growl", RoarIntervalSec = 7.5f, RoarDurationSec = 0.75f,
                        Parameters = new Dictionary<string, float> { { "maxJumpHeight", 90f }, { "maxJumpDistance", 120f }, { "jumpFuelCost", 25f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "twin_dart", DisplayName = "Twin Golden Dart", Slot = WeaponSlotType.Basic, Damage = 78f, BlastRadius = 26f, Element = ElementTag.Kinetic, ProjectileSpeedScale = 1.08f, Knockback = 120f, ProjectileCount = 2, SpreadDeg = 3.5f },
                            new WeaponConfig { Id = "pounce_blast", DisplayName = "Pounce Charge", Slot = WeaponSlotType.Special, Damage = 165f, BlastRadius = 38f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.04f, Knockback = 215f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "gilded_flurry", DisplayName = "Gilded Flurry", Slot = WeaponSlotType.Ultimate, Damage = 95f, BlastRadius = 30f, Element = ElementTag.Kinetic, ProjectileSpeedScale = 1.15f, Knockback = 140f, ProjectileCount = 3, SpreadDeg = 5f, RequiresFullGauge = true }
                        }
                    };

                case "eagle":
                    return new RobotDefinition
                    {
                        Id = "eagle", DisplayName = "Eagle", Role = "Aerial Raider", Habitat = HabitatType.Aerial,
                        MaxHp = 840f, MaxFuel = 160f, MoveSpeed = 135f, FuelPerPx = 0.48f,
                        MinAimAngleDeg = -40f, MaxAimAngleDeg = 65f, MaxSlopeDeg = 60f, StepClimbHeight = 24f, SlopeFuelPenalty = 0.50f,
                        Radius = 24f, MaxLaunchSpeed = 820f, RoarEventName = "eagle_screech", RoarIntervalSec = 6.8f, RoarDurationSec = 0.85f,
                        Parameters = new Dictionary<string, float> { { "crashDamagePerPx", 0.45f }, { "airFuelBonus", 40f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "talon_bomb", DisplayName = "Talon Bomb", Slot = WeaponSlotType.Basic, Damage = 135f, BlastRadius = 34f, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.02f, Knockback = 175f },
                            new WeaponConfig { Id = "gale_feather", DisplayName = "Gale Feather", Slot = WeaponSlotType.Special, Damage = 145f, BlastRadius = 40f, BlastShape = BlastShape.Directional, Element = ElementTag.Kinetic, ProjectileSpeedScale = 1.16f, Knockback = 240f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "dive_payload", DisplayName = "Skybreaker Payload", Slot = WeaponSlotType.Ultimate, Damage = 120f, BlastRadius = 42f, BlastShape = BlastShape.EllipseTall, Element = ElementTag.Fire, ProjectileSpeedScale = 1.05f, Knockback = 210f, ProjectileCount = 3, SpreadDeg = 8f, RequiresFullGauge = true }
                        }
                    };

                case "rhinoceros":
                case "rhino":
                    return new RobotDefinition
                    {
                        Id = "rhinoceros", DisplayName = "Rhinoceros", Role = "Ramming Juggernaut", Habitat = HabitatType.Land,
                        MaxHp = 1180f, MaxFuel = 115f, MoveSpeed = 90f, FuelPerPx = 0.68f,
                        MinAimAngleDeg = -12f, MaxAimAngleDeg = 60f, MaxSlopeDeg = 46f, StepClimbHeight = 18f, SlopeFuelPenalty = 1.0f,
                        Radius = 26f, MaxLaunchSpeed = 790f, RoarEventName = "rhino_snort", RoarIntervalSec = 7.8f, RoarDurationSec = 0.8f,
                        Parameters = new Dictionary<string, float> { { "ramSelfDamage", 40f }, { "ramTargetDamage", 95f }, { "ramPushForce", 220f }, { "ramCooldown", 1f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "horn_slug", DisplayName = "Horn Slug", Slot = WeaponSlotType.Basic, Damage = 145f, BlastRadius = 36f, Element = ElementTag.Kinetic, ProjectileSpeedScale = 1.02f, Knockback = 230f },
                            new WeaponConfig { Id = "battering_shell", DisplayName = "Battering Shell", Slot = WeaponSlotType.Special, Damage = 160f, BlastRadius = 48f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.98f, Knockback = 310f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "stampede_blast", DisplayName = "Iron Stampede", Slot = WeaponSlotType.Ultimate, Damage = 225f, BlastRadius = 58f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Explosive, Knockback = 360f, RequiresFullGauge = true }
                        }
                    };

                case "crocodile":
                case "croc":
                    return new RobotDefinition
                    {
                        Id = "crocodile", DisplayName = "Crocodile", Role = "Ambush Grappler", Habitat = HabitatType.Amphibious,
                        MaxHp = 1080f, MaxFuel = 115f, MoveSpeed = 86f, FuelPerPx = 0.65f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 62f, MaxSlopeDeg = 45f, StepClimbHeight = 16f, SlopeFuelPenalty = 1.0f,
                        Radius = 25f, MaxLaunchSpeed = 800f, RoarEventName = "croc_snap", RoarIntervalSec = 8.2f, RoarDurationSec = 0.72f,
                        Parameters = new Dictionary<string, float> { { "grabRange", 46f }, { "biteDamage", 110f }, { "throwAngleMin", 25f }, { "throwAngleMax", 155f }, { "throwSpeedMin", 280f }, { "throwSpeedMax", 560f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "swamp_mortar", DisplayName = "Swamp Mortar", Slot = WeaponSlotType.Basic, Damage = 140f, BlastRadius = 36f, Element = ElementTag.Explosive, Knockback = 180f },
                            new WeaponConfig { Id = "bog_splash", DisplayName = "Bog Splash", Slot = WeaponSlotType.Special, Damage = 135f, BlastRadius = 50f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Water, ProjectileSpeedScale = 0.98f, Knockback = 225f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "death_roll_charge", DisplayName = "Apex Crunch", Slot = WeaponSlotType.Ultimate, Damage = 215f, BlastRadius = 52f, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.04f, Knockback = 295f, RequiresFullGauge = true }
                        }
                    };

                case "wolf":
                    return new RobotDefinition
                    {
                        Id = "wolf", DisplayName = "Wolf", Role = "Pack Summoner", Habitat = HabitatType.Land,
                        MaxHp = 940f, MaxFuel = 130f, MoveSpeed = 112f, FuelPerPx = 0.58f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 70f, MaxSlopeDeg = 52f, StepClimbHeight = 20f, SlopeFuelPenalty = 0.85f,
                        Radius = 23f, MaxLaunchSpeed = 830f, RoarEventName = "wolf_howl", RoarIntervalSec = 7.2f, RoarDurationSec = 1.15f,
                        Parameters = new Dictionary<string, float> { { "maxActivePups", 5f }, { "pupMaxTurns", 5f }, { "pupStepDist", 28f }, { "pupBiteDamage", 65f }, { "pupCraterRadius", 34f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "howl_rocket", DisplayName = "Howl Rocket", Slot = WeaponSlotType.Basic, Damage = 130f, BlastRadius = 34f, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.05f, Knockback = 175f },
                            new WeaponConfig { Id = "pack_pod", DisplayName = "Twin Pack Pod", Slot = WeaponSlotType.Special, Damage = 85f, BlastRadius = 30f, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.06f, Knockback = 150f, CooldownTurns = 2, ProjectileCount = 2, SpreadDeg = 5f },
                            new WeaponConfig { Id = "lunar_salvo", DisplayName = "Lunar Missile Salvo", Slot = WeaponSlotType.Ultimate, Damage = 95f, BlastRadius = 36f, Element = ElementTag.Explosive, ProjectileSpeedScale = 1.12f, Knockback = 200f, ProjectileCount = 3, SpreadDeg = 6.5f, RequiresFullGauge = true }
                        }
                    };

                case "mole":
                    return new RobotDefinition
                    {
                        Id = "mole", DisplayName = "Mole", Role = "Subterranean Sapper", Habitat = HabitatType.Subterranean,
                        MaxHp = 960f, MaxFuel = 125f, MoveSpeed = 92f, FuelPerPx = 0.62f,
                        MinAimAngleDeg = -15f, MaxAimAngleDeg = 66f, MaxSlopeDeg = 55f, StepClimbHeight = 20f, SlopeFuelPenalty = 0.80f,
                        Radius = 22f, MaxLaunchSpeed = 790f, RoarEventName = "mole_sniff", RoarIntervalSec = 9.0f, RoarDurationSec = 0.7f,
                        Parameters = new Dictionary<string, float> { { "maxSafeUndergroundTurns", 3f }, { "suffocationDamage", 90f }, { "digFuelMultiplier", 1.15f }, { "tunnelRadius", 20f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "drill_shell", DisplayName = "Drill Shell", Slot = WeaponSlotType.Basic, Damage = 135f, BlastRadius = 40f, BlastShape = BlastShape.EllipseTall, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.98f, Knockback = 175f },
                            new WeaponConfig { Id = "sinkhole_bomb", DisplayName = "Sinkhole Bomb", Slot = WeaponSlotType.Special, Damage = 140f, BlastRadius = 54f, BlastShape = BlastShape.EllipseTall, Element = ElementTag.Explosive, ProjectileSpeedScale = 0.95f, Knockback = 210f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "core_rupture", DisplayName = "Core Rupture", Slot = WeaponSlotType.Ultimate, Damage = 205f, BlastRadius = 64f, Element = ElementTag.Fire, Knockback = 270f, RequiresFullGauge = true }
                        }
                    };

                case "shark":
                    return new RobotDefinition
                    {
                        Id = "shark", DisplayName = "Shark", Role = "Aquatic Hunter", Habitat = HabitatType.Aquatic,
                        MaxHp = 980f, MaxFuel = 140f, MoveSpeed = 122f, FuelPerPx = 0.54f,
                        MinAimAngleDeg = -20f, MaxAimAngleDeg = 72f, MaxSlopeDeg = 45f, StepClimbHeight = 18f, SlopeFuelPenalty = 1.2f,
                        Radius = 24f, MaxLaunchSpeed = 830f, RoarEventName = "shark_chomp", RoarIntervalSec = 7.6f, RoarDurationSec = 0.78f,
                        Parameters = new Dictionary<string, float> { { "bleedTicks", 3f }, { "bleedTickDamage", 35f }, { "hasVisualBlood", 0f }, { "dryLandDamage", 45f }, { "breachSpeed", 420f } },
                        Weapons = new List<WeaponConfig>
                        {
                            new WeaponConfig { Id = "torpedo_shot", DisplayName = "Hydro Torpedo", Slot = WeaponSlotType.Basic, Damage = 130f, BlastRadius = 35f, Element = ElementTag.Water, ProjectileSpeedScale = 1.04f, Knockback = 180f },
                            new WeaponConfig { Id = "serrated_lance", DisplayName = "Serrated Lance", Slot = WeaponSlotType.Special, Damage = 150f, BlastRadius = 32f, BlastShape = BlastShape.Directional, Element = ElementTag.Pierce, ProjectileSpeedScale = 1.14f, Knockback = 190f, CooldownTurns = 2 },
                            new WeaponConfig { Id = "maelstrom_bite", DisplayName = "Maelstrom Surge", Slot = WeaponSlotType.Ultimate, Damage = 200f, BlastRadius = 56f, BlastShape = BlastShape.EllipseWide, Element = ElementTag.Water, ProjectileSpeedScale = 1.05f, Knockback = 280f, RequiresFullGauge = true }
                        }
                    };

                default:
                    throw new ArgumentException($"Unknown robot species id: '{speciesId}'", nameof(speciesId));
            }
        }
    }
}

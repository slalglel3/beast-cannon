using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeastCannon.UnityClient.Data
{
    /// <summary>
    /// Normalized species identifier matching SharedData/robots.json and BeastCannon.Core.
    /// </summary>
    public static class RobotSpeciesIds
    {
        public const string Lion = "lion";
        public const string Giraffe = "giraffe";
        public const string Elephant = "elephant";
        public const string Turtle = "turtle";
        public const string Chameleon = "chameleon";
        public const string Leopard = "leopard";
        public const string Eagle = "eagle";
        public const string Rhinoceros = "rhinoceros";
        public const string Crocodile = "crocodile";
        public const string Wolf = "wolf";
        public const string Mole = "mole";
        public const string Shark = "shark";
        public const string WolfPup = "wolf_pup";

        public static readonly string[] PlayableTwelve =
        {
            Lion, Giraffe, Elephant, Turtle, Chameleon, Leopard,
            Eagle, Rhinoceros, Crocodile, Wolf, Mole, Shark
        };
    }

    public enum HabitatKind
    {
        Land,
        Amphibious,
        Aquatic,
        Aerial,
        Subterranean
    }

    public enum WeatherKind
    {
        Clear,
        RainShower,
        Gust,
        HighTide,
        LowTide
    }

    public enum TerrainMaterialByte : byte
    {
        Empty = 0,
        Soil = 1,
        Rock = 2,
        Mud = 3,
        Moss = 4,
        Bedrock = 5
    }

    /// <summary>
    /// All-ages mechanical status indicator. NEVER renders red blood.
    /// </summary>
    public enum HudAlertKind
    {
        None = 0,
        BleedAlert = 1,
        MustSurface = 2,
        Submerged = 3,
        ElectricShock = 4,
        Burn = 5,
        Stealth = 6,
        ShellDefense = 7
    }

    [Serializable]
    public sealed class RigPivotEntry
    {
        public float x;
        public float y;

        public Vector2 ToVector2() => new Vector2(x, y);
    }

    [Serializable]
    public sealed class RobotRigManifestEntry
    {
        public string id;
        public string fullPath;
        public string bodyPath;
        public string turretPath;
        public string headPartPath;
        public string dirtMoundPath;
        public int width;
        public int height;
        public RigPivotEntry bodyCenter = new RigPivotEntry { x = 0.5f, y = 0.5f };
        public float feetGroundY = 0.94f;
        public RigPivotEntry turretPivot = new RigPivotEntry { x = 0.48f, y = 0.34f };
        public RigPivotEntry muzzleTip = new RigPivotEntry { x = 0.86f, y = 0.28f };
        public RigPivotEntry headPivot = new RigPivotEntry { x = 0.68f, y = 0.38f };
        public RigPivotEntry jawPivot = new RigPivotEntry { x = 0.78f, y = 0.46f };
        public RigPivotEntry tailPivot = new RigPivotEntry { x = 0.16f, y = 0.50f };
        public RigPivotEntry eyePos = new RigPivotEntry { x = 0.76f, y = 0.34f };
        public List<RigPivotEntry> legPivots = new List<RigPivotEntry>();
    }

    [Serializable]
    public sealed class RigManifestFile
    {
        public string version;
        public List<RobotRigManifestEntry> robots = new List<RobotRigManifestEntry>();

        public RobotRigManifestEntry Find(string id)
        {
            if (robots == null || string.IsNullOrEmpty(id)) return null;
            string key = id.ToLowerInvariant();
            for (int i = 0; i < robots.Count; i++)
            {
                if (string.Equals(robots[i].id, key, StringComparison.OrdinalIgnoreCase))
                    return robots[i];
            }
            return null;
        }
    }

    [Serializable]
    public sealed class AnimationProfileDto
    {
        public string id;
        public string gaitType;
        public float strideLength = 24f;
        public float cycleHz = 2.0f;
        public float bodyBobPx = 4f;
        public float bodyPitchDeg = 3f;
        public float spineFlex = 0.05f;
        public float headBob = 3f;
        public float tailWave = 0.08f;
        public float wingFlap = 0f;
        public float neckSwing = 0f;
        public float roarIntervalSec = 5.5f;
        public float roarDurationSec = 1.0f;
        public float roarJawDeg = 18f;
        public float roarHeadTiltDeg = -14f;
        public string roarEventName = "roar";
        public string[] idleFidgets;
        public string[] specialAnimTriggers;
    }

    [Serializable]
    public sealed class AnimationCatalogDto
    {
        public List<AnimationProfileDto> animations = new List<AnimationProfileDto>();
    }

    [Serializable]
    public sealed class ExplosionLogDto
    {
        public float x;
        public float y;
        public float radius;
        public int shape; // 0 = Circle, 1 = Ellipse
        public float depth;
        public string sourceId;
    }

    [Serializable]
    public sealed class MotionSnapshotDto
    {
        public string entityId;
        public string speciesId;
        public int teamId;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public float slopeDeg;
        public float aimAngleDeg;
        public int facingSign = 1; // +1 right, -1 left
        public float hp;
        public float maxHp = 1000f;
        public float fuel;
        public float maxFuel = 120f;
        public float gaitPhase;
        public string locomotionMode; // Idle, Walk, Swim, Breach, Fly, Crash, Burrow, Jump, Thrash, Retract
        public bool isGrounded = true;
        public bool isAirborne;
        public bool isBurrowed;
        public bool mustSurface;
        public bool isStealthed;
        public bool isShellRetracted;
        public bool hasBleedAlert; // Strictly bloodless status indicator
        public int bleedTicksRemaining;
        public bool isSubmerged;
        public int undergroundTurns;
        public string activeRoarEvent;
        public float roarTimer;
    }

    [Serializable]
    public sealed class TurnPlayerBadgeDto
    {
        public string playerId;
        public string displayName;
        public string speciesId;
        public int teamId;
        public string teamColorHex;
        public float hpRatio = 1f;
        public bool isAlive = true;
        public bool isActive;
        public bool isAi;
        public bool hasBleedAlert;
    }

    [Serializable]
    public sealed class RoomSummaryDto
    {
        public string roomId;
        public string hostName;
        public string hostIp;
        public int wsPort;
        public int playerCount;
        public int maxPlayers;
        public string mapId;
        public bool inProgress;
    }
}

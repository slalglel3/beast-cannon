using System;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;

namespace BeastCannon.Core.World
{
    public interface IWorldEvent
    {
        string EventType { get; }
    }

    public sealed class GroundTremorEvent : IWorldEvent
    {
        public string EventType => "GroundTremor";
        public string SourceId { get; set; } = string.Empty;
        public Vec2f Origin { get; set; }
        public float Radius { get; set; } = 180f;
        public float ShiftMin { get; set; } = -3f;
        public float ShiftMax { get; set; } = 3f;

        public GroundTremorEvent() { }

        public GroundTremorEvent(string sourceId, Vec2f origin, float radius = 180f, float shiftMin = -3f, float shiftMax = 3f)
        {
            SourceId = sourceId;
            Origin = origin;
            Radius = radius;
            ShiftMin = shiftMin;
            ShiftMax = shiftMax;
        }
    }

    public sealed class ExplosionEvent : IWorldEvent
    {
        public string EventType => "Explosion";
        public int SequenceIndex { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; }
        public BlastShape Shape { get; set; } = BlastShape.Circle;
        public float Damage { get; set; }
        public float Knockback { get; set; } = 180f;
        public string SourceId { get; set; } = string.Empty;
        public ElementTag Element { get; set; } = ElementTag.Explosive;
        public DamageType DamageType { get; set; } = DamageType.Explosive;
        public bool IsCritical { get; set; }

        public ExplosionEvent() { }

        public ExplosionEvent(
            float x,
            float y,
            float radius,
            BlastShape shape,
            float damage,
            string sourceId = "",
            ElementTag element = ElementTag.Explosive,
            float knockback = 180f,
            DamageType damageType = DamageType.Explosive,
            bool isCritical = false)
        {
            X = x;
            Y = y;
            Radius = radius;
            Shape = shape;
            Damage = damage;
            SourceId = sourceId;
            Element = element;
            Knockback = knockback;
            DamageType = damageType;
            IsCritical = isCritical;
        }
    }

    public sealed class TurnEvent : IWorldEvent
    {
        public string EventType => "Turn";
        public int TurnNumber { get; set; }
        public string ActivePlayerId { get; set; } = string.Empty;
        public int ActiveTeamId { get; set; }
        public bool IsTurnStart { get; set; }

        public TurnEvent() { }

        public TurnEvent(int turnNumber, string activePlayerId, int activeTeamId, bool isTurnStart)
        {
            TurnNumber = turnNumber;
            ActivePlayerId = activePlayerId;
            ActiveTeamId = activeTeamId;
            IsTurnStart = isTurnStart;
        }
    }

    public sealed class RoarEvent : IWorldEvent
    {
        public string EventType => "Roar";
        public string SourceId { get; set; } = string.Empty;
        public string SpeciesId { get; set; } = string.Empty;
        public string RoarName { get; set; } = string.Empty;
        public string Trigger { get; set; } = "idle";
        public Vec2f Origin { get; set; }
        public float DurationSec { get; set; } = 0.8f;
        public float Intensity { get; set; } = 1f;

        public RoarEvent() { }

        public RoarEvent(string sourceId, string speciesId, string roarName, string trigger, Vec2f origin, float durationSec = 0.8f, float intensity = 1f)
        {
            SourceId = sourceId;
            SpeciesId = speciesId;
            RoarName = roarName;
            Trigger = trigger;
            Origin = origin;
            DurationSec = durationSec;
            Intensity = intensity;
        }
    }

    public sealed class GaitStepEvent : IWorldEvent
    {
        public string EventType => "GaitStep";
        public string SourceId { get; set; } = string.Empty;
        public string SpeciesId { get; set; } = string.Empty;
        public Vec2f Position { get; set; }
        public float GaitPhase { get; set; }
        public float StrideDistance { get; set; }
        public string LocomotionMode { get; set; } = "walk";

        public GaitStepEvent() { }

        public GaitStepEvent(string sourceId, string speciesId, Vec2f position, float gaitPhase, float strideDistance, string locomotionMode = "walk")
        {
            SourceId = sourceId;
            SpeciesId = speciesId;
            Position = position;
            GaitPhase = gaitPhase;
            StrideDistance = strideDistance;
            LocomotionMode = locomotionMode;
        }
    }

    public sealed class StatusAppliedEvent : IWorldEvent
    {
        public string EventType => "StatusApplied";
        public string TargetId { get; set; } = string.Empty;
        public string SourceId { get; set; } = string.Empty;
        public string StatusId { get; set; } = string.Empty;
        public int RemainingTurns { get; set; }
        public bool HasVisualBlood { get; set; } = false;
        public string HudIndicator { get; set; } = string.Empty;

        public StatusAppliedEvent() { }

        public StatusAppliedEvent(string targetId, string sourceId, string statusId, int remainingTurns, bool hasVisualBlood, string hudIndicator)
        {
            TargetId = targetId;
            SourceId = sourceId;
            StatusId = statusId;
            RemainingTurns = remainingTurns;
            HasVisualBlood = hasVisualBlood;
            HudIndicator = hudIndicator;
        }
    }

    public sealed class DamageDealtEvent : IWorldEvent
    {
        public string EventType => "DamageDealt";
        public string SourceId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public float FinalDamage { get; set; }
        public DamageType DamageType { get; set; }
        public bool IsCritical { get; set; }
        public float TargetHpAfter { get; set; }
        public Vec2f Position { get; set; }

        public DamageDealtEvent() { }

        public DamageDealtEvent(string sourceId, string targetId, float finalDamage, DamageType damageType, bool isCritical, float targetHpAfter, Vec2f position)
        {
            SourceId = sourceId;
            TargetId = targetId;
            FinalDamage = finalDamage;
            DamageType = damageType;
            IsCritical = isCritical;
            TargetHpAfter = targetHpAfter;
            Position = position;
        }
    }

    public sealed class ProjectileFiredEvent : IWorldEvent
    {
        public string EventType => "ProjectileFired";
        public string ProjectileId { get; set; } = string.Empty;
        public string OwnerId { get; set; } = string.Empty;
        public string WeaponSlot { get; set; } = "basic";
        public Vec2f Origin { get; set; }
        public Vec2f InitialVelocity { get; set; }
        public bool TrajectoryVisibleToAll { get; set; } = true;
        public ElementTag Element { get; set; } = ElementTag.Kinetic;

        public ProjectileFiredEvent() { }

        public ProjectileFiredEvent(string projectileId, string ownerId, string weaponSlot, Vec2f origin, Vec2f initialVelocity, bool trajectoryVisibleToAll, ElementTag element)
        {
            ProjectileId = projectileId;
            OwnerId = ownerId;
            WeaponSlot = weaponSlot;
            Origin = origin;
            InitialVelocity = initialVelocity;
            TrajectoryVisibleToAll = trajectoryVisibleToAll;
            Element = element;
        }
    }

    public sealed class EntityThrownEvent : IWorldEvent
    {
        public string EventType => "EntityThrown";
        public string ThrowerId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public float ThrowAngleDeg { get; set; }
        public float ThrowSpeed { get; set; }
        public Vec2f ThrowVelocity { get; set; }
        public float SwingDurationSec { get; set; } = 0.65f;

        public EntityThrownEvent() { }

        public EntityThrownEvent(string throwerId, string targetId, float throwAngleDeg, float throwSpeed, Vec2f throwVelocity, float swingDurationSec = 0.65f)
        {
            ThrowerId = throwerId;
            TargetId = targetId;
            ThrowAngleDeg = throwAngleDeg;
            ThrowSpeed = throwSpeed;
            ThrowVelocity = throwVelocity;
            SwingDurationSec = swingDurationSec;
        }
    }

    public sealed class WeatherChangedEvent : IWorldEvent
    {
        public string EventType => "WeatherChanged";
        public WeatherType Previous { get; set; }
        public WeatherType Current { get; set; }
        public WeatherType NextPreview { get; set; }
        public int RemainingTurns { get; set; }

        public WeatherChangedEvent() { }

        public WeatherChangedEvent(WeatherType previous, WeatherType current, WeatherType nextPreview, int remainingTurns)
        {
            Previous = previous;
            Current = current;
            NextPreview = nextPreview;
            RemainingTurns = remainingTurns;
        }
    }

    public sealed class WaterSplashEvent : IWorldEvent
    {
        public string EventType => "WaterSplash";
        public float X { get; set; }
        public float SurfaceY { get; set; }
        public float Intensity { get; set; }
        public string SourceId { get; set; } = string.Empty;

        public WaterSplashEvent() { }

        public WaterSplashEvent(float x, float surfaceY, float intensity, string sourceId = "")
        {
            X = x;
            SurfaceY = surfaceY;
            Intensity = intensity;
            SourceId = sourceId;
        }
    }

    public sealed class WaterConductionEvent : IWorldEvent
    {
        public string EventType => "WaterConduction";
        public float StartX { get; set; }
        public float EndX { get; set; }
        public float Damage { get; set; }
        public string SourceId { get; set; } = string.Empty;

        public WaterConductionEvent() { }

        public WaterConductionEvent(float startX, float endX, float damage, string sourceId = "")
        {
            StartX = startX;
            EndX = endX;
            Damage = damage;
            SourceId = sourceId;
        }
    }

    public sealed class TunnelCarvedEvent : IWorldEvent
    {
        public string EventType => "TunnelCarved";
        public float X { get; set; }
        public float Y { get; set; }
        public float Radius { get; set; }
        public string SourceId { get; set; } = string.Empty;

        public TunnelCarvedEvent() { }

        public TunnelCarvedEvent(float x, float y, float radius, string sourceId = "")
        {
            X = x;
            Y = y;
            Radius = radius;
            SourceId = sourceId;
        }
    }

    public sealed class EntitySpawnedEvent : IWorldEvent
    {
        public string EventType => "EntitySpawned";
        public string EntityId { get; set; } = string.Empty;
        public string EntityKind { get; set; } = string.Empty;
        public string OwnerId { get; set; } = string.Empty;
        public Vec2f Position { get; set; }

        public EntitySpawnedEvent() { }

        public EntitySpawnedEvent(string entityId, string entityKind, string ownerId, Vec2f position)
        {
            EntityId = entityId;
            EntityKind = entityKind;
            OwnerId = ownerId;
            Position = position;
        }
    }
}

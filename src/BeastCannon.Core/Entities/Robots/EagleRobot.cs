using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Aerial raider with free airborne FlightState ignoring water and terrain height.
    /// Taking any non-fall damage while airborne immediately triggers ForceCrash(),
    /// dropping under gravity and inflicting Fall damage proportional to fall distance on landing.
    /// </summary>
    public sealed class EagleRobot : AnimalRobot
    {
        public bool IsAirborne => Motion.IsAirborne;
        public bool IsCrashing { get; private set; }
        public float FallStartY { get; private set; }
        public float CrashDamagePerPx { get; }
        public float AirFuelBonus { get; }

        public override float EffectiveMaxFuel => IsAirborne
            ? Definition.MaxFuel + AirFuelBonus
            : Definition.MaxFuel;

        public EagleRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            CrashDamagePerPx = definition.GetParam("crashDamagePerPx", 0.45f);
            AirFuelBonus = definition.GetParam("airFuelBonus", 40f);
        }

        public void EnterFlight(float liftPx = 0f, WorldContext? ctx = null)
        {
            if (!IsAlive || IsGrabbed) return;
            Motion.IsAirborne = true;
            IsCrashing = false;
            IsGrounded = false;
            Velocity = Vec2f.Zero;
            Motion.Locomotion = LocomotionMode.Fly;

            if (liftPx > 0f)
            {
                Position = new Vec2f(Position.X, MathF.Max(Radius, Position.Y - liftPx));
            }
            if (ctx != null)
            {
                Fuel = MathF.Min(EffectiveMaxFuel, Fuel + AirFuelBonus * 0.5f);
                EmitRoar("takeoff_screech", ctx, 0.9f);
            }
        }

        public void LandSafely()
        {
            Motion.IsAirborne = false;
            IsCrashing = false;
            Motion.Locomotion = LocomotionMode.Idle;
        }

        public void ForceCrash(WorldContext ctx)
        {
            if (!Motion.IsAirborne && IsCrashing) return;
            FallStartY = Position.Y;
            Motion.IsAirborne = false;
            IsCrashing = true;
            IsGrounded = false;
            Velocity = new Vec2f(Velocity.X * 0.25f, 40f);
            Motion.Locomotion = LocomotionMode.Crash;
            EmitRoar("crash_screech", ctx, 1.15f);
        }

        protected override bool TryAdvancePosition(float dirSign, float nextX, float stepPx, WorldContext ctx, out float fuelCost)
        {
            if (IsAirborne)
            {
                // Airborne flight ignores water, slopes, and terrain height.
                fuelCost = stepPx * Definition.FuelPerPx * 0.72f;
                if (Fuel < fuelCost * 0.25f) return false;
                Position = new Vec2f(nextX, Position.Y);
                CurrentSlopeDeg = 0f;
                Motion.BodyPitchDeg = 0f;
                Motion.Locomotion = LocomotionMode.Fly;
                return true;
            }
            return base.TryAdvancePosition(dirSign, nextX, stepPx, ctx, out fuelCost);
        }

        protected override void AdvanceGait(float movedPx, WorldContext ctx)
        {
            if (IsAirborne)
            {
                Motion.Locomotion = LocomotionMode.Fly;
                Motion.GaitPhase = (Motion.GaitPhase + movedPx * 0.09f) % (MathF.PI * 2f);
                ctx.Publish(new GaitStepEvent(Id, SpeciesId, Position, Motion.GaitPhase, movedPx, "fly"));
                return;
            }
            base.AdvanceGait(movedPx, ctx);
        }

        public override void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            bool wasAirborne = IsAirborne;
            base.ReceiveDamage(dmg, ctx);
            if (wasAirborne && dmg.FinalDamage > 0f && dmg.Type != DamageType.Fall && IsAlive)
            {
                ForceCrash(ctx);
            }
        }

        protected override void OnLanded(float impactSpeed, WorldContext ctx)
        {
            if (IsCrashing)
            {
                float fallDistance = MathF.Max(0f, Position.Y - FallStartY);
                float fallDmg = MathF.Max(15f, fallDistance * CrashDamagePerPx);
                IsCrashing = false;
                Motion.Locomotion = LocomotionMode.Idle;
                ReceiveDamage(new DamageContext
                {
                    Source = null,
                    Target = this,
                    BaseDamage = fallDmg,
                    Type = DamageType.Fall
                }, ctx);
                return;
            }
            base.OnLanded(impactSpeed, ctx);
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            if (IsAirborne)
            {
                LandSafely();
                return true;
            }
            float lift = targetDir.HasValue && targetDir.Value.Y < -0.1f ? 90f : 65f;
            EnterFlight(lift, ctx);
            return true;
        }
    }
}

using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Subterranean sapper that burrows through TerrainMaterial.Soil carving circular tunnels.
    /// Staying underground >= 3 turns sets MustSurfaceThisTurn = true on next turn start;
    /// ending that turn still underground inflicts SuffocationDamage (90). Surfacing resets counter.
    /// </summary>
    public sealed class MoleRobot : AnimalRobot
    {
        public bool BurrowMode => Motion.IsBurrowed;
        public int UndergroundTurns { get; private set; }
        public bool MustSurfaceThisTurn { get; private set; }

        public int MaxSafeUndergroundTurns { get; }
        public float SuffocationDamage { get; }
        public float DigFuelMultiplier { get; }
        public float TunnelRadius { get; }

        public MoleRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            MaxSafeUndergroundTurns = (int)System.Math.Round(definition.GetParam("maxSafeUndergroundTurns", 3f));
            SuffocationDamage = definition.GetParam("suffocationDamage", 90f);
            DigFuelMultiplier = definition.GetParam("digFuelMultiplier", 1.15f);
            TunnelRadius = definition.GetParam("tunnelRadius", 20f);
        }

        public void EnterBurrow(WorldContext ctx)
        {
            if (!IsAlive || IsGrabbed) return;
            Motion.IsBurrowed = true;
            Motion.Locomotion = LocomotionMode.Burrow;
            Velocity = Vec2f.Zero;

            // Tuck slightly below surface into Soil and carve entry chamber
            float burrowY = System.Math.Clamp(Position.Y + 14f, Radius, ctx.Terrain.AbyssY - Radius);
            Position = new Vec2f(Position.X, burrowY);
            int carved = ctx.Terrain.CarveTunnel(Position.X, Position.Y, TunnelRadius, canCarveRock: false, recordLog: true, sourceId: Id);
            if (carved > 0)
            {
                ctx.Publish(new TunnelCarvedEvent(Position.X, Position.Y, TunnelRadius, Id));
            }
            EmitRoar("burrow_sniff", ctx, 0.75f);
        }

        public void Surface(WorldContext ctx)
        {
            Motion.IsBurrowed = false;
            UndergroundTurns = 0;
            MustSurfaceThisTurn = false;
            Motion.HasSurfaceWarning = false;
            Motion.Locomotion = LocomotionMode.Idle;

            if (ctx.Terrain.FindSurfaceY(Position.X, 0f, ctx.Terrain.Height, out float surfY, out _))
            {
                if (Position.Y + Radius > surfY)
                {
                    Position = new Vec2f(Position.X, surfY - Radius);
                }
            }
            IsGrounded = true;
            EmitRoar("surface_pant", ctx, 0.8f);
        }

        public bool ToggleBurrow(WorldContext ctx)
        {
            if (BurrowMode)
            {
                Surface(ctx);
                return false;
            }
            EnterBurrow(ctx);
            return true;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            ToggleBurrow(ctx);
            return true;
        }

        protected override bool TryAdvancePosition(float dirSign, float nextX, float stepPx, WorldContext ctx, out float fuelCost)
        {
            if (BurrowMode)
            {
                TerrainMaterial aheadMat = ctx.Terrain.GetMaterial((int)MathF.Round(nextX), (int)MathF.Round(Position.Y));
                if (aheadMat == TerrainMaterial.Bedrock || aheadMat == TerrainMaterial.Rock)
                {
                    fuelCost = 0f;
                    return false;
                }

                fuelCost = stepPx * Definition.FuelPerPx * DigFuelMultiplier;
                if (Fuel < fuelCost * 0.25f) return false;

                Position = new Vec2f(nextX, Position.Y);
                int carved = ctx.Terrain.CarveTunnel(Position.X, Position.Y, TunnelRadius, canCarveRock: false, recordLog: true, sourceId: Id);
                if (carved > 0)
                {
                    ctx.Publish(new TunnelCarvedEvent(Position.X, Position.Y, TunnelRadius, Id));
                }
                Motion.Locomotion = LocomotionMode.Burrow;
                return true;
            }
            return base.TryAdvancePosition(dirSign, nextX, stepPx, ctx, out fuelCost);
        }

        protected override void AdvanceGait(float movedPx, WorldContext ctx)
        {
            if (BurrowMode)
            {
                Motion.Locomotion = LocomotionMode.Burrow;
                Motion.GaitPhase = (Motion.GaitPhase + movedPx * 0.14f) % (MathF.PI * 2f);
                ctx.Publish(new GaitStepEvent(Id, SpeciesId, Position, Motion.GaitPhase, movedPx, "burrow"));
                return;
            }
            base.AdvanceGait(movedPx, ctx);
        }

        public override void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            base.OnTurnStarted(ev, ctx);
            if (!IsAlive || ev.ActivePlayerId != Id) return;

            if (BurrowMode)
            {
                UndergroundTurns++;
                if (UndergroundTurns >= MaxSafeUndergroundTurns)
                {
                    MustSurfaceThisTurn = true;
                    Motion.HasSurfaceWarning = true;
                    EmitRoar("surface_warning", ctx, 1.0f);
                }
            }
        }

        public override void OnTurnEnded(TurnEvent ev, WorldContext ctx)
        {
            if (IsAlive && ev.ActivePlayerId == Id && BurrowMode && (MustSurfaceThisTurn || UndergroundTurns >= MaxSafeUndergroundTurns))
            {
                ReceiveDamage(new DamageContext
                {
                    Source = null,
                    Target = this,
                    BaseDamage = SuffocationDamage,
                    Type = DamageType.Suffocation
                }, ctx);
                EmitRoar("suffocate", ctx, 1.1f);
            }
            base.OnTurnEnded(ev, ctx);
        }
    }
}

using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Agile striker capable of executing a fuel-consuming parabolic leap over ledges
    /// and obstacles up to MaxJumpHeight / MaxJumpDistance. Blocked if a wall exceeds MaxJumpHeight.
    /// </summary>
    public sealed class LeopardRobot : AnimalRobot
    {
        public float MaxJumpHeight { get; }
        public float MaxJumpDistance { get; }
        public float JumpFuelCost { get; }

        public LeopardRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            MaxJumpHeight = definition.GetParam("maxJumpHeight", 90f);
            MaxJumpDistance = definition.GetParam("maxJumpDistance", 120f);
            JumpFuelCost = definition.GetParam("jumpFuelCost", 25f);
        }

        public bool TryJump(float direction, WorldContext ctx)
        {
            if (!CanMove || Fuel < JumpFuelCost || MathF.Abs(direction) < 0.001f)
            {
                return false;
            }

            float dirSign = direction >= 0f ? 1f : -1f;
            float startX = Position.X;
            float startY = Position.Y;
            float targetX = System.Math.Clamp(startX + dirSign * MaxJumpDistance, Radius, ctx.Terrain.Width - Radius);
            float spanX = targetX - startX;
            if (MathF.Abs(spanX) < 6f) return false;

            // Check obstacle height directly ahead along the path — block if any wall column exceeds MaxJumpHeight above start feet
            float startFeetY = startY + Radius;
            float landingY = startY;
            bool foundLanding = false;
            const int samples = 24;

            for (int i = 1; i <= samples; i++)
            {
                float t = (float)i / samples;
                float sampleX = startX + spanX * t;
                float arcOffsetY = 4f * MaxJumpHeight * t * (1f - t);
                float sampleY = startY - arcOffsetY;

                // Check if terrain rises above startFeetY - MaxJumpHeight (unclimbable sheer wall)
                if (ctx.Terrain.FindSurfaceY(sampleX, 0f, ctx.Terrain.Height, out float colSurfaceY, out _))
                {
                    float wallHeight = startFeetY - colSurfaceY;
                    if (wallHeight > MaxJumpHeight)
                    {
                        return false;
                    }
                    // If the descending half hits a ledge at or below MaxJumpHeight, land cleanly there
                    if (t >= 0.45f && sampleY + Radius >= colSurfaceY && !foundLanding)
                    {
                        landingY = colSurfaceY - Radius;
                        targetX = sampleX;
                        foundLanding = true;
                        break;
                    }
                }

                // Sweep circle clearance only for overhead ceilings near the apex; vertical ledges <= MaxJumpHeight are cleared.
                if (t >= 0.3f && t <= 0.6f && ctx.Terrain.CheckCircleSolid(new Vec2f(sampleX, sampleY), Radius * 0.5f))
                {
                    return false;
                }
            }

            if (!foundLanding)
            {
                if (ctx.Terrain.FindSurfaceY(targetX, System.Math.Max(0f, startY - MaxJumpHeight), MaxJumpHeight + 260f, out float surfY, out _))
                {
                    landingY = surfY - Radius;
                }
                else
                {
                    landingY = startY;
                }
            }

            Motion.FacingSign = dirSign;
            FacingAngleDeg = dirSign >= 0f ? 0f : 180f;
            Fuel = MathF.Max(0f, Fuel - JumpFuelCost);
            Position = new Vec2f(targetX, landingY);
            Velocity = Vec2f.Zero;

            var postSupport = ctx.Terrain.SampleSupport(Position, Radius);
            IsGrounded = postSupport.IsGrounded;
            CurrentSlopeDeg = postSupport.SlopeDeg;
            Motion.Locomotion = LocomotionMode.Jump;
            Motion.GaitPhase = (Motion.GaitPhase + MathF.PI) % (MathF.PI * 2f);

            ctx.Publish(new GaitStepEvent(Id, SpeciesId, Position, Motion.GaitPhase, MathF.Abs(targetX - startX), "jump"));
            EmitRoar("pounce_growl", ctx, 0.85f);
            return true;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            float dir = targetDir.HasValue && MathF.Abs(targetDir.Value.X) > 0.01f
                ? targetDir.Value.X
                : Motion.FacingSign;
            return TryJump(dir, ctx);
        }
    }
}

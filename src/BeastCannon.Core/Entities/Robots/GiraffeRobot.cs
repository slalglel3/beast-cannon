using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// High-angle long-range sniper with elevated cannon pitch (up to 88°),
    /// steep slope climbing (70°), high step climb, and minimal slope fuel penalty (0.25x).
    /// </summary>
    public sealed class GiraffeRobot : AnimalRobot
    {
        private readonly float _maxAimAngleDeg;
        private readonly float _maxSlopeDeg;
        private readonly float _slopeFuelPenalty;
        private readonly float _stepClimbHeight;

        public override float MaxAimAngleDeg => _maxAimAngleDeg;
        public override float EffectiveMaxSlopeDeg => _maxSlopeDeg;
        public override float EffectiveSlopeFuelPenalty => _slopeFuelPenalty;
        public override float StepClimbHeight => _stepClimbHeight;

        public GiraffeRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            _maxAimAngleDeg = definition.GetParam("maxAimAngleDeg", MathF.Max(88f, definition.MaxAimAngleDeg));
            _maxSlopeDeg = definition.GetParam("maxSlopeDeg", MathF.Max(70f, definition.MaxSlopeDeg));
            _slopeFuelPenalty = definition.GetParam("slopeFuelPenalty", 0.25f);
            _stepClimbHeight = MathF.Max(34f, definition.StepClimbHeight);
        }

        protected override void OnAfterMoved(float totalMovedPx, WorldContext ctx)
        {
            base.OnAfterMoved(totalMovedPx, ctx);
            if (CurrentSlopeDeg >= 45f)
            {
                EmitRoar("high_climb", ctx, 0.7f);
            }
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            // Raise neck/turret toward high-angle sniper pitch and emit gentle hum vocalization.
            Aim(MaxAimAngleDeg);
            EmitRoar("neck_raise", ctx, 0.75f);
            return true;
        }
    }
}

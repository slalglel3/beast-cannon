using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Heavy seismic bruiser that emits a GroundTremorEvent every StepDistance px moved.
    /// WorldContext broadcasts tremors strictly via IShakable so tilting, slipping, falling,
    /// boulder rolls, and submerging emerge naturally from terrain contact physics.
    /// </summary>
    public sealed class ElephantRobot : AnimalRobot
    {
        private float _distanceSinceLastStep;
        private int _tremorCountSinceTrumpet;

        public float StepDistance { get; }
        public float TremorRadius { get; }
        public float TremorShiftMin { get; }
        public float TremorShiftMax { get; }

        public ElephantRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            StepDistance = definition.GetParam("stepDistance", 12f);
            TremorRadius = definition.GetParam("tremorRadius", 180f);
            TremorShiftMin = definition.GetParam("tremorShiftMin", -3f);
            TremorShiftMax = definition.GetParam("tremorShiftMax", 3f);
        }

        protected override void OnMovedStep(float movedPx, WorldContext ctx)
        {
            _distanceSinceLastStep += MathF.Abs(movedPx);
            while (_distanceSinceLastStep >= StepDistance)
            {
                _distanceSinceLastStep -= StepDistance;
                ctx.Publish(new GroundTremorEvent(
                    sourceId: Id,
                    origin: Position,
                    radius: TremorRadius,
                    shiftMin: TremorShiftMin,
                    shiftMax: TremorShiftMax));

                _tremorCountSinceTrumpet++;
                if (_tremorCountSinceTrumpet >= 4)
                {
                    _tremorCountSinceTrumpet = 0;
                    EmitRoar("stomp_trumpet", ctx, 0.9f);
                }
            }
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            // Ground stomp action emits an immediate tremor + trumpet roar.
            ctx.Publish(new GroundTremorEvent(
                sourceId: Id,
                origin: Position,
                radius: TremorRadius,
                shiftMin: TremorShiftMin,
                shiftMax: TremorShiftMax));
            EmitRoar("trumpet", ctx, 1.2f);
            return true;
        }
    }
}

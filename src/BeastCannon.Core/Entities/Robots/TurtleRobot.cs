using System;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Entities.Robots
{
    public enum TurtleMode
    {
        Attack = 0,
        Defense = 1
    }

    /// <summary>
    /// Amphibious fortress tank with toggleable Attack/Defense stance.
    /// Defense mode retracts head & legs into shell, cutting incoming damage to 0.35x
    /// while reducing speed (0.45x), max fuel (0.50x), and max climbable slope (22°).
    /// </summary>
    public sealed class TurtleRobot : AnimalRobot
    {
        public TurtleMode CurrentMode { get; private set; } = TurtleMode.Attack;
        public bool ShellRetracted => Motion.ShellRetracted;

        public float DefenseIncomingMultiplier { get; }
        public float DefenseSpeedScale { get; }
        public float DefenseMaxFuelScale { get; }
        public float DefenseMaxSlopeDeg { get; }

        public override float EffectiveMoveSpeed => CurrentMode == TurtleMode.Defense
            ? Definition.MoveSpeed * DefenseSpeedScale
            : Definition.MoveSpeed;

        public override float EffectiveMaxFuel => CurrentMode == TurtleMode.Defense
            ? Definition.MaxFuel * DefenseMaxFuelScale
            : Definition.MaxFuel;

        public override float EffectiveMaxSlopeDeg => CurrentMode == TurtleMode.Defense
            ? DefenseMaxSlopeDeg
            : Definition.MaxSlopeDeg;

        public TurtleRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
            DefenseIncomingMultiplier = definition.GetParam("defenseIncomingMultiplier", 0.35f);
            DefenseSpeedScale = definition.GetParam("defenseSpeedScale", 0.45f);
            DefenseMaxFuelScale = definition.GetParam("defenseMaxFuelScale", 0.50f);
            DefenseMaxSlopeDeg = definition.GetParam("defenseMaxSlopeDeg", 22f);
        }

        public TurtleMode ToggleMode(WorldContext? ctx = null)
        {
            if (CurrentMode == TurtleMode.Attack)
            {
                CurrentMode = TurtleMode.Defense;
                Motion.ShellRetracted = true;
                Motion.Locomotion = LocomotionMode.ShellRetracted;
                Fuel = MathF.Min(Fuel, EffectiveMaxFuel);
                if (ctx != null)
                {
                    EmitRoar("shell_retract", ctx, 0.8f);
                }
            }
            else
            {
                CurrentMode = TurtleMode.Attack;
                Motion.ShellRetracted = false;
                Motion.Locomotion = ResolveIdleLocomotion();
                if (ctx != null)
                {
                    EmitRoar("shell_peek", ctx, 0.65f);
                }
            }
            return CurrentMode;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            ToggleMode(ctx);
            return true;
        }

        public override void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx)
        {
            base.ModifyIncomingDamage(dmg, ctx);
            if (CurrentMode == TurtleMode.Defense)
            {
                dmg.Multiplier *= DefenseIncomingMultiplier;
            }
        }
    }
}

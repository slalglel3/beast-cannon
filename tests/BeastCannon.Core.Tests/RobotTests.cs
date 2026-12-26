using System;
using System.Collections.Generic;
using System.Linq;
using BeastCannon.Core.AI;
using BeastCannon.Core.Entities.Projectiles;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Entities.Summons;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;
using Xunit;

namespace BeastCannon.Core.Tests
{
    public sealed class RobotTests
    {
        [Fact]
        public void RobotFactory_CreatesAll12ConcreteSpecies()
        {
            var ids = RobotFactory.GetAllSpeciesIds();
            Assert.Equal(12, ids.Count);

            var types = new HashSet<Type>();
            foreach (var id in ids)
            {
                var robot = RobotFactory.CreateByType($"r_{id}", id, new Vec2f(200f, 300f), 0);
                Assert.NotNull(robot);
                Assert.Equal(id, robot.SpeciesId);
                types.Add(robot.GetType());
            }
            Assert.Equal(12, types.Count);
        }

        [Fact]
        public void Lion_1000Shots_CritRateConvergesNear20Percent_CritIs2x_EmitsRoarEvent()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(seed: 2026);
            var lion = (LionRobot)RobotFactory.CreateByType("lion_1", "lion", new Vec2f(300f, 316f), 0);
            ctx.AddEntity(lion);

            int roarCount = 0;
            ctx.EventDispatched += ev =>
            {
                if (ev is RoarEvent r && r.SourceId == lion.Id) roarCount++;
            };

            const int shots = 1000;
            int crits = 0;
            float baseDamage = lion.Definition.GetWeapon(WeaponSlotType.Basic).Damage;

            for (int i = 0; i < shots; i++)
            {
                var dmg = new DamageContext { Source = lion, BaseDamage = baseDamage, Type = DamageType.Explosive };
                lion.ModifyOutgoingDamage(dmg, ctx);
                if (dmg.IsCritical)
                {
                    crits++;
                    Assert.Equal(2.0f, dmg.Multiplier, 3);
                    Assert.Equal(baseDamage * 2.0f, dmg.FinalDamage, 2);
                }
                else
                {
                    Assert.Equal(1.0f, dmg.Multiplier, 3);
                }
            }
            ctx.PumpEvents();

            float rate = (float)crits / shots;
            Assert.InRange(rate, 0.15f, 0.25f);
            Assert.True(roarCount > 0, "Expected Lion to emit RoarEvent on crits");
        }

        [Fact]
        public void Giraffe_ClimbsSteepSlopeWhereStandardRobotFails_AndAimsUpTo88Deg()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 360);
            // Build a steep ~60 degree ramp from x=320 to x=440 (rise 200 over run 120 -> ~59 deg)
            for (int x = 320; x < 500; x++)
            {
                int topY = x < 440 ? 360 - (int)((x - 320) * 1.65f) : 162;
                ctx.Terrain.FillRect(x, topY, x, 359, TerrainMaterial.Soil);
            }

            var giraffe = (GiraffeRobot)RobotFactory.CreateByType("giraffe_1", "giraffe", new Vec2f(300f, 336f), 0);
            var lion = (LionRobot)RobotFactory.CreateByType("lion_1", "lion", new Vec2f(300f, 336f), 1);

            giraffe.Aim(88f);
            lion.Aim(88f);
            Assert.Equal(88f, giraffe.AimAngleDeg, 1);
            Assert.True(lion.AimAngleDeg < 88f);

            float giraffeMoved = giraffe.Move(1f, 120f, ctx);
            float lionMoved = lion.Move(1f, 120f, ctx);

            Assert.True(giraffeMoved > lionMoved, $"Expected giraffe ({giraffeMoved}) to climb farther than lion ({lionMoved})");
            Assert.True(giraffe.Position.Y < 336f, $"Expected giraffe to gain elevation, Y={giraffe.Position.Y}");
        }

        [Fact]
        public void Elephant_MoveStepEmitsGroundTremor_ShiftsIShakableWithin3PxAndReEvaluatesSupport()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 320);
            var elephant = (ElephantRobot)RobotFactory.CreateByType("ele_1", "elephant", new Vec2f(220f, 292f), 0);
            var boulder = new RollingBoulder("boulder_edge", new Vec2f(340f, 298f), 22f);
            var nearby = RobotFactory.CreateByType("target_1", "lion", new Vec2f(300f, 296f), 1);
            ctx.AddEntity(elephant);
            ctx.AddEntity(boulder);
            ctx.AddEntity(nearby);
            ctx.PumpEvents();

            int tremorEvents = 0;
            ctx.EventDispatched += ev =>
            {
                if (ev is GroundTremorEvent g && g.SourceId == elephant.Id)
                {
                    tremorEvents++;
                    Assert.Equal(-3f, g.ShiftMin);
                    Assert.Equal(3f, g.ShiftMax);
                }
            };

            float startTargetX = nearby.Position.X;
            elephant.Move(1f, 60f, ctx);
            ctx.PumpEvents();

            Assert.True(tremorEvents >= 4, $"Expected >=4 tremor events over 60px (StepDistance=12), got {tremorEvents}");
            Assert.True(boulder.LastTremorShiftCount >= 4);
            Assert.True(MathF.Abs(nearby.Position.X - startTargetX) <= 3f * tremorEvents + 0.01f);
        }

        [Fact]
        public void Turtle_DefenseModeShrinksMobilityAndSlope_SetsShellRetracted_AndReducesDamageTo35Percent()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var turtle = (TurtleRobot)RobotFactory.CreateByType("turtle_1", "turtle", new Vec2f(300f, 316f), 0);
            ctx.AddEntity(turtle);

            float atkSpeed = turtle.EffectiveMoveSpeed;
            float atkFuel = turtle.EffectiveMaxFuel;
            float atkSlope = turtle.EffectiveMaxSlopeDeg;
            Assert.False(turtle.Motion.ShellRetracted);

            turtle.ToggleMode(ctx);
            Assert.True(turtle.Motion.ShellRetracted);
            Assert.Equal(atkSpeed * 0.45f, turtle.EffectiveMoveSpeed, 2);
            Assert.Equal(atkFuel * 0.50f, turtle.EffectiveMaxFuel, 2);
            Assert.Equal(22f, turtle.EffectiveMaxSlopeDeg, 2);
            Assert.True(turtle.EffectiveMaxSlopeDeg < atkSlope);

            float hpBefore = turtle.Hp;
            turtle.ReceiveDamage(new DamageContext { BaseDamage = 200f, Type = DamageType.Explosive, Target = turtle }, ctx);
            Assert.Equal(hpBefore - 70f, turtle.Hp, 2); // 200 * 0.35 = 70
        }

        [Fact]
        public void Chameleon_HiddenOnTurnStart_RevealedOnMove_ProjectileTrajectoryAlwaysVisible()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var cham = (ChameleonRobot)RobotFactory.CreateByType("cham_1", "chameleon", new Vec2f(300f, 318f), 0);
            ctx.AddEntity(cham);

            cham.OnTurnStarted(new TurnEvent(1, cham.Id, 0, true), ctx);
            Assert.Equal(VisibilityState.Hidden, cham.GetVisibilityFor(1));
            Assert.Equal(VisibilityState.Visible, cham.GetVisibilityFor(0));

            // Firing while camouflaged still produces visible projectile trajectory
            var projectiles = cham.FireWeapon(WeaponSlotType.Basic, 0.5f, ctx);
            Assert.NotEmpty(projectiles);
            Assert.True(projectiles[0].TrajectoryVisibleToAll);

            // Moving immediately reveals Chameleon
            cham.Move(1f, 20f, ctx);
            Assert.Equal(VisibilityState.Visible, cham.GetVisibilityFor(1));
        }

        [Fact]
        public void Leopard_JumpClearsObstacleWithinLimit_BlockedAboveMaxJumpHeight()
        {
            // Case 1: Low obstacle (50px <= MaxJumpHeight 90px) -> cleared
            var ctxLow = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 360);
            ctxLow.Terrain.FillRect(340, 310, 365, 359, TerrainMaterial.Rock); // 50px high wall
            var leoLow = (LeopardRobot)RobotFactory.CreateByType("leo_low", "leopard", new Vec2f(300f, 338f), 0);
            ctxLow.AddEntity(leoLow);

            bool jumpedLow = leoLow.TryJump(1f, ctxLow);
            Assert.True(jumpedLow, "Leopard should clear 50px wall within 90px limit");
            Assert.True(leoLow.Position.X > 365f);

            // Case 2: High wall (140px > MaxJumpHeight 90px) -> blocked
            var ctxHigh = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 360);
            ctxHigh.Terrain.FillRect(340, 220, 380, 359, TerrainMaterial.Rock); // 140px high wall
            var leoHigh = (LeopardRobot)RobotFactory.CreateByType("leo_high", "leopard", new Vec2f(300f, 338f), 0);
            ctxHigh.AddEntity(leoHigh);

            float startX = leoHigh.Position.X;
            bool jumpedHigh = leoHigh.TryJump(1f, ctxHigh);
            Assert.False(jumpedHigh, "Leopard should be blocked by 140px wall exceeding 90px limit");
            Assert.Equal(startX, leoHigh.Position.X);
        }

        [Fact]
        public void Eagle_AirborneIgnoresWater_HitForcesCrashAndDealsFallDamage()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 380, seaLevelY: 340f);
            ctx.Water.AddWaterBody(200f, 700f, 340f);
            var eagle = (EagleRobot)RobotFactory.CreateByType("eagle_1", "eagle", new Vec2f(260f, 356f), 0);
            ctx.AddEntity(eagle);

            eagle.EnterFlight(liftPx: 140f, ctx);
            Assert.True(eagle.IsAirborne);
            float flightY = eagle.Position.Y;

            // Fly over water basin without submerging
            eagle.Move(1f, 80f, ctx);
            Assert.False(eagle.IsSubmerged);
            Assert.Equal(flightY, eagle.Position.Y, 1);

            // Take damage mid-flight -> ForceCrash!
            var damageEvents = new List<DamageDealtEvent>();
            ctx.EventDispatched += ev =>
            {
                if (ev is DamageDealtEvent d && d.TargetId == eagle.Id) damageEvents.Add(d);
            };

            eagle.ReceiveDamage(new DamageContext { BaseDamage = 50f, Type = DamageType.Explosive, Target = eagle }, ctx);
            Assert.False(eagle.IsAirborne);
            Assert.True(eagle.IsCrashing);

            for (int i = 0; i < 180; i++)
            {
                ctx.Step(1f / 60f);
                if (!eagle.IsCrashing) break;
            }

            Assert.False(eagle.IsCrashing);
            Assert.Contains(damageEvents, d => d.DamageType == DamageType.Fall && d.FinalDamage > 15f);
        }

        [Fact]
        public void Rhinoceros_CollisionDamagesBothRhinoAndTarget_AndPushesTargetBack()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var rhino = (RhinocerosRobot)RobotFactory.CreateByType("rhino_1", "rhinoceros", new Vec2f(300f, 314f), 0);
            var target = RobotFactory.CreateByType("victim_1", "lion", new Vec2f(340f, 316f), 1);
            ctx.AddEntity(rhino);
            ctx.AddEntity(target);

            float rhinoHp0 = rhino.Hp;
            float targetHp0 = target.Hp;

            rhino.OnCollide(target, new CollisionInfo(new Vec2f(320f, 315f), Vec2f.Right, 6f, Vec2f.Zero), ctx);

            Assert.Equal(rhinoHp0 - 40f, rhino.Hp, 1);
            Assert.Equal(targetHp0 - 95f, target.Hp, 1);
            Assert.True(target.Velocity.X > 0f, "Expected target to be pushed right away from Rhino");
        }

        [Fact]
        public void Crocodile_BiteAndThrow_DisabledWhenFar_EnabledWhenAdjacentThrowsWithRng()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(seed: 99);
            var croc = (CrocodileRobot)RobotFactory.CreateByType("croc_1", "crocodile", new Vec2f(300f, 315f), 0);
            var farTarget = RobotFactory.CreateByType("far_1", "lion", new Vec2f(500f, 316f), 1);
            ctx.AddEntity(croc);
            ctx.AddEntity(farTarget);

            Assert.False(croc.CanBiteAndThrow(ctx));
            Assert.False(croc.BiteAndThrow(ctx));

            // Move target adjacent (within GrabRange = 46f)
            farTarget.Position = new Vec2f(336f, 316f);
            EntityThrownEvent? thrownEv = null;
            ctx.EventDispatched += ev =>
            {
                if (ev is EntityThrownEvent e) thrownEv = e;
            };

            float hp0 = farTarget.Hp;
            Assert.True(croc.CanBiteAndThrow(ctx));
            Assert.True(croc.BiteAndThrow(ctx));
            ctx.PumpEvents();

            Assert.Equal(hp0 - 110f, farTarget.Hp, 1);
            Assert.Equal(LocomotionMode.GrabThrash, croc.Motion.Locomotion);
            Assert.NotNull(thrownEv);
            Assert.InRange(thrownEv!.ThrowAngleDeg, 25f, 155f);
            Assert.InRange(thrownEv.ThrowSpeed, 280f, 560f);
        }

        [Fact]
        public void Wolf_SummonsOnePupPerTurnUpToMax5_EmitsHowlRoar()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var wolf = (WolfRobot)RobotFactory.CreateByType("wolf_1", "wolf", new Vec2f(300f, 317f), 0);
            ctx.AddEntity(wolf);

            int howls = 0;
            ctx.EventDispatched += ev =>
            {
                if (ev is RoarEvent r && r.SourceId == wolf.Id && r.Trigger == "summon_howl") howls++;
            };

            for (int t = 1; t <= 7; t++)
            {
                ctx.Publish(new TurnEvent(t, wolf.Id, 0, true));
                ctx.PumpEvents();
                int pupCount = ctx.GetEntitiesOf<WolfPup>().Count(p => p.IsAlive && p.OwnerId == wolf.Id);
                Assert.True(pupCount <= 5, $"Turn {t}: active pups exceeded 5 ({pupCount})");
            }

            Assert.True(howls >= 1, "Expected Wolf summon howl RoarEvent");
        }

        [Fact]
        public void Mole_BurrowsSoilTunnel_WarnsAtTurn3_SuffocatesAtTurn4_ResetsOnSurface()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 260, material: TerrainMaterial.Soil);
            var mole = (MoleRobot)RobotFactory.CreateByType("mole_1", "mole", new Vec2f(300f, 238f), 0);
            ctx.AddEntity(mole);

            mole.EnterBurrow(ctx);
            Assert.True(mole.BurrowMode);
            float moved = mole.Move(1f, 30f, ctx);
            Assert.True(moved > 0f);
            Assert.Equal(TerrainMaterial.Empty, ctx.Terrain.GetMaterial((int)mole.Position.X, (int)mole.Position.Y));

            float hpBefore = mole.Hp;
            for (int t = 1; t <= 2; t++)
            {
                mole.OnTurnStarted(new TurnEvent(t, mole.Id, 0, true), ctx);
                Assert.False(mole.MustSurfaceThisTurn);
                mole.OnTurnEnded(new TurnEvent(t, mole.Id, 0, false), ctx);
                Assert.Equal(hpBefore, mole.Hp);
            }

            // Turn 3 underground -> warning set
            mole.OnTurnStarted(new TurnEvent(3, mole.Id, 0, true), ctx);
            Assert.True(mole.MustSurfaceThisTurn);

            // End turn 3/4 underground without surfacing -> suffocation damage!
            mole.OnTurnEnded(new TurnEvent(3, mole.Id, 0, false), ctx);
            Assert.Equal(hpBefore - 90f, mole.Hp, 1);

            // Surfacing resets counter & warning
            mole.Surface(ctx);
            Assert.False(mole.BurrowMode);
            Assert.Equal(0, mole.UndergroundTurns);
            Assert.False(mole.MustSurfaceThisTurn);
        }

        [Fact]
        public void Shark_AttachesBloodlessBleedStatus_AquaticAdvantageAndDryLandPenalty()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 420, seaLevelY: 320f);
            ctx.Water.AddWaterBody(200f, 700f, 320f);
            // Raised dry-land shelf above seaLevelY (320) at X=[760..1023]
            ctx.Terrain.FillRect(760, 260, 1023, 419, TerrainMaterial.Soil);

            var shark = (SharkRobot)RobotFactory.CreateByType("shark_1", "shark", new Vec2f(350f, 380f), 0);
            var target = RobotFactory.CreateByType("lion_t", "lion", new Vec2f(520f, 380f), 1);
            ctx.AddEntity(shark);
            ctx.AddEntity(target);

            Assert.False(shark.HasVisualBlood);
            Assert.Equal(HudStatusIndicator.BleedAlert, shark.HudIndicator);

            // Aquatic movement: low fuel drag inside water body
            shark.Tick(ctx, 0.016f);
            Assert.True(shark.IsSubmerged);
            float fuelBeforeSwim = shark.Fuel;
            float movedSwim = shark.Move(1f, 40f, ctx);
            float swimFuelCost = fuelBeforeSwim - shark.Fuel;
            Assert.True(movedSwim > 0f);

            // Attack attaches BleedStatusEffect
            var dmg = new DamageContext { Source = shark, Target = target, BaseDamage = 50f, Type = DamageType.Explosive };
            shark.ModifyOutgoingDamage(dmg, ctx);
            target.ReceiveDamage(dmg, ctx);
            Assert.True(target.HasStatus<BleedStatusEffect>());
            Assert.True(target.HasBleedAlert);
            Assert.False(target.GetStatus<BleedStatusEffect>()!.HasVisualBlood);

            // Verify 3 ticks x 35 dmg
            float afterHitHp = target.Hp;
            for (int t = 0; t < 4; t++) target.TickStatusesOnTurnStart(ctx);
            Assert.Equal(afterHitHp - 105f, target.Hp, 1);

            // Dry land penalty when shark ends turn on raised shelf above seaLevelY
            shark.Position = new Vec2f(850f, 236f);
            shark.Tick(ctx, 0.016f);
            Assert.False(shark.IsSubmerged);
            float fuelBeforeDry = shark.Fuel;
            float movedDry = shark.Move(1f, 40f, ctx);
            float dryFuelCost = fuelBeforeDry - shark.Fuel;
            Assert.True(movedDry > 0f);
            Assert.True(swimFuelCost < dryFuelCost, $"Expected swim cost ({swimFuelCost}) < dry land cost ({dryFuelCost})");

            float dryHp0 = shark.Hp;
            shark.OnTurnEnded(new TurnEvent(1, shark.Id, 0, false), ctx);
            Assert.Equal(dryHp0 - shark.DryLandDamage, shark.Hp, 1);
        }

        [Fact]
        public void TacticalAI_ReturnsValidDecisionAcrossAllDifficulties_AndPrioritizesBoulderAndWater()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 360, seaLevelY: 330f);
            var aiActor = RobotFactory.CreateByType("cham_ai", "chameleon", new Vec2f(220f, 338f), 0);
            var enemy = RobotFactory.CreateByType("enemy_1", "lion", new Vec2f(640f, 336f), 1);
            var boulder = new RollingBoulder("b_above", new Vec2f(640f, 220f), 22f);
            ctx.AddEntity(aiActor);
            ctx.AddEntity(enemy);
            ctx.AddEntity(boulder);

            var ai = new TacticalAI();
            foreach (AiDifficulty diff in Enum.GetValues(typeof(AiDifficulty)))
            {
                var decision = ai.Decide(aiActor, ctx, diff);
                Assert.Equal(enemy.Id, decision.TargetEntityId);
                Assert.InRange(decision.AimAngleDeg, aiActor.MinAimAngleDeg, aiActor.MaxAimAngleDeg);
                Assert.InRange(decision.PowerRatio, 0.15f, 1.0f);
                if (diff >= AiDifficulty.Tactical)
                {
                    Assert.Equal("undermine_boulder", decision.TacticalReason);
                }
            }
        }
    }
}

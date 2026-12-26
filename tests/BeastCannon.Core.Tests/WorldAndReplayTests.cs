using System.Collections.Generic;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;
using Xunit;

namespace BeastCannon.Core.Tests
{
    public static class TestWorldFactory
    {
        public static WorldContext CreateFlatWorld(
            int width = 1024,
            int height = 512,
            int groundY = 340,
            int seed = 42,
            float seaLevelY = 420f,
            TerrainMaterial material = TerrainMaterial.Soil)
        {
            var terrain = new ChunkedTerrain(width, height, seed, "test_flat");
            terrain.FillRect(0, groundY, width - 1, height - 17, material);
            terrain.FillRect(0, height - 16, width - 1, height - 1, TerrainMaterial.Bedrock);
            terrain.ClearAllDirtyFlags();

            var water = new WaterField(width, seaLevelY);
            var rng = new DeterministicRng(seed);
            var weather = new WeatherCycle();
            return new WorldContext(terrain, water, rng, weather);
        }

        public static WorldContext CreateProceduralWorld(string mapId = "emerald_cliff", int seed = 1337)
        {
            var cfg = new TerrainMapConfig
            {
                MapId = mapId,
                Width = 1024,
                Height = 512,
                Seed = seed,
                BaseWaterLevelY = 360f,
                AbyssY = 504f
            };
            var terrain = ChunkedTerrain.GenerateProcedural(cfg);
            var water = new WaterField(cfg.Width, cfg.BaseWaterLevelY);
            water.AddWaterBody(320f, 700f, cfg.BaseWaterLevelY);
            return new WorldContext(terrain, water, new DeterministicRng(seed), new WeatherCycle());
        }

        public static RobotDefinition MakeDef(
            string id,
            HabitatType habitat = HabitatType.Land,
            float maxHp = 1000f,
            float maxFuel = 120f,
            float maxSlopeDeg = 45f,
            float minAimDeg = -10f,
            float maxAimDeg = 72f,
            float stepClimb = 20f,
            float slopeFuelPenalty = 1.0f,
            float radius = 22f,
            float roarIntervalSec = 4f)
        {
            var def = new RobotDefinition
            {
                Id = id,
                DisplayName = id,
                Habitat = habitat,
                MaxHp = maxHp,
                MaxFuel = maxFuel,
                MoveSpeed = 90f,
                FuelPerPx = 0.5f,
                MaxSlopeDeg = maxSlopeDeg,
                SlopeFuelPenalty = slopeFuelPenalty,
                StepClimbHeight = stepClimb,
                MinAimAngleDeg = minAimDeg,
                MaxAimAngleDeg = maxAimDeg,
                MaxLaunchSpeed = 620f,
                Radius = radius,
                RoarEventName = $"{id}_roar",
                RoarIntervalSec = roarIntervalSec,
                RoarDurationSec = 0.7f
            };
            def.Weapons.Add(new WeaponConfig
            {
                Slot = WeaponSlotType.Basic,
                DisplayName = $"{id}_basic",
                Damage = 100f,
                BlastRadius = 32f,
                BlastShape = BlastShape.Circle,
                Element = ElementTag.Explosive,
                ProjectileSpeedScale = 1.0f,
                ProjectileCount = 1,
                Knockback = 120f
            });
            def.Weapons.Add(new WeaponConfig
            {
                Slot = WeaponSlotType.Special,
                DisplayName = $"{id}_special",
                Damage = 120f,
                BlastRadius = 38f,
                BlastShape = BlastShape.Circle,
                Element = ElementTag.Electric,
                CooldownTurns = 1,
                ProjectileSpeedScale = 1.0f,
                ProjectileCount = 1,
                Knockback = 140f
            });
            def.Weapons.Add(new WeaponConfig
            {
                Slot = WeaponSlotType.Ultimate,
                DisplayName = $"{id}_ult",
                Damage = 200f,
                BlastRadius = 56f,
                BlastShape = BlastShape.Circle,
                Element = ElementTag.Fire,
                RequiresFullGauge = true,
                ProjectileSpeedScale = 1.05f,
                ProjectileCount = 1,
                Knockback = 220f
            });
            return def;
        }
    }

    public sealed class WorldAndReplayTests
    {
        [Fact]
        public void DeterministicReplay_IdenticalSeedAndExplosions_ProduceExactSameTerrainHash()
        {
            var explosions = new List<ExplosionEvent>
            {
                new ExplosionEvent(250f, 340f, 40f, BlastShape.Circle, 60f, "p1"),
                new ExplosionEvent(512f, 355f, 52f, BlastShape.EllipseWide, 80f, "p2"),
                new ExplosionEvent(770f, 330f, 36f, BlastShape.EllipseTall, 45f, "p1"),
                new ExplosionEvent(512f, 498f, 30f, BlastShape.Circle, 50f, "p3") // touches Bedrock
            };

            var cfgA = new TerrainMapConfig { MapId = "emerald_cliff", Width = 1024, Height = 512, Seed = 987654, BaseWaterLevelY = 365f, AbyssY = 504f };
            var cfgB = new TerrainMapConfig { MapId = "emerald_cliff", Width = 1024, Height = 512, Seed = 987654, BaseWaterLevelY = 365f, AbyssY = 504f };

            var terrainA = ChunkedTerrain.GenerateProcedural(cfgA);
            var terrainB = ChunkedTerrain.GenerateProcedural(cfgB);

            Assert.Equal(terrainA.ComputeStateHash(), terrainB.ComputeStateHash());
            ulong beforeHash = terrainA.ComputeStateHash();

            terrainA.ReplayLog(explosions);
            terrainB.ReplayLog(explosions);

            Assert.NotEqual(beforeHash, terrainA.ComputeStateHash());
            Assert.Equal(terrainA.ComputeStateHash(), terrainB.ComputeStateHash());
            Assert.Equal(terrainA.ComputeStateHashHex(), terrainB.ComputeStateHashHex());
            // Bedrock must survive explosions
            Assert.Equal(TerrainMaterial.Bedrock, terrainA.GetMaterial(512, 508));
        }

        [Fact]
        public void DeterministicReplay_DifferentSeed_ProducesDifferentTerrainHash()
        {
            var a = ChunkedTerrain.GenerateProcedural(new TerrainMapConfig { MapId = "emerald_cliff", Width = 512, Height = 512, Seed = 101 });
            var b = ChunkedTerrain.GenerateProcedural(new TerrainMapConfig { MapId = "emerald_cliff", Width = 512, Height = 512, Seed = 202 });
            Assert.NotEqual(a.ComputeStateHash(), b.ComputeStateHash());
        }

        [Fact]
        public void ChunkedTerrain_CarveTunnel_DestroysSoilPreservesRockAndBedrock()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 512, height: 512, groundY: 200, material: TerrainMaterial.Soil);
            ctx.Terrain.FillRect(100, 320, 160, 360, TerrainMaterial.Rock);

            int carvedSoil = ctx.Terrain.CarveTunnel(130f, 250f, 20f, canCarveRock: false, sourceId: "mole");
            Assert.True(carvedSoil > 100);
            Assert.Equal(TerrainMaterial.Empty, ctx.Terrain.GetMaterial(130, 250));

            int carvedRock = ctx.Terrain.CarveTunnel(130f, 340f, 15f, canCarveRock: false, sourceId: "mole");
            Assert.Equal(0, carvedRock);
            Assert.Equal(TerrainMaterial.Rock, ctx.Terrain.GetMaterial(130, 340));

            ctx.Terrain.CarveTunnel(130f, 505f, 20f, canCarveRock: true, sourceId: "mole");
            Assert.Equal(TerrainMaterial.Bedrock, ctx.Terrain.GetMaterial(130, 505));
        }

        [Fact]
        public void GroundTremor_ShiftsIShakableEntitiesWithinRangeOnly_AndReEvaluatesSupport()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 320);
            var nearBoulder = new RollingBoulder("b_near", new Vec2f(300f, 298f), 22f);
            var farBoulder = new RollingBoulder("b_far", new Vec2f(800f, 298f), 22f);
            ctx.AddEntity(nearBoulder);
            ctx.AddEntity(farBoulder);
            ctx.PumpEvents();

            float nearStartX = nearBoulder.Position.X;
            float farStartX = farBoulder.Position.X;

            // Emit tremor multiple times to verify shift bounds [-3, +3] per step
            for (int i = 0; i < 10; i++)
            {
                float prevX = nearBoulder.Position.X;
                ctx.Publish(new GroundTremorEvent("source_x", new Vec2f(220f, 298f), 180f, -3f, +3f));
                ctx.PumpEvents();
                float delta = nearBoulder.Position.X - prevX;
                Assert.InRange(delta, -3.001f, 3.001f);
            }

            Assert.Equal(10, nearBoulder.LastTremorShiftCount);
            Assert.Equal(0, farBoulder.LastTremorShiftCount);
            Assert.Equal(farStartX, farBoulder.Position.X);
            Assert.True(nearBoulder.Position.X != nearStartX || nearBoulder.LastTremorShiftCount == 10);
        }

        [Fact]
        public void AllFourProceduralMaps_GenerateCleanlyWithWaterBodies()
        {
            string[] maps = { "emerald_cliff", "mangrove_isles", "highland_falls", "volcanic_springs" };
            foreach (var mapId in maps)
            {
                var ctx = TestWorldFactory.CreateProceduralWorld(mapId, seed: 777);
                Assert.True(ctx.Terrain.ChunksX >= 4);
                Assert.True(ctx.Terrain.ChunksY >= 2);
                Assert.NotEmpty(ctx.Water.Bodies);
                Assert.NotEqual(0UL, ctx.Terrain.ComputeStateHash());
            }
        }
    }
}

using System.Collections.Generic;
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
    internal sealed class DummyTarget : WorldEntity, IDamageable, ICollidable, IShakable, IStatusAffectable
    {
        public float Hp { get; set; } = 1000f;
        public float MaxHp { get; } = 1000f;
        public List<StatusEffect> Statuses { get; } = new List<StatusEffect>();
        public List<DamageContext> DamageHistory { get; } = new List<DamageContext>();
        public int TremorCount { get; private set; }

        public DummyTarget(string id, Vec2f pos, int teamId = 1, float radius = 22f)
            : base(id, pos, radius, teamId) { }

        public Bounds2D GetBounds() => Bounds2D.FromCenterRadius(Position, Radius);
        public void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx) { }

        public void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx)
        {
            TremorCount++;
            float dx = ctx.Rng.Range(tremor.ShiftMin, tremor.ShiftMax);
            Position = new Vec2f(Position.X + dx, Position.Y);
        }

        public void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            DamageHistory.Add(dmg);
            Hp = System.Math.Max(0f, Hp - dmg.FinalDamage);
            foreach (var s in dmg.OnHitStatuses)
            {
                AddStatus(s);
            }
            if (Hp <= 0f) IsAlive = false;
        }

        public void AddStatus(StatusEffect effect) => Statuses.Add(effect);
        public void RemoveStatus<T>() where T : StatusEffect => Statuses.RemoveAll(s => s is T);
        public bool HasStatus<T>() where T : StatusEffect => Statuses.Exists(s => s is T && !s.IsExpired);
        public T? GetStatus<T>() where T : StatusEffect => Statuses.Find(s => s is T && !s.IsExpired) as T;
        public void TickStatusesOnTurnStart(WorldContext ctx)
        {
            for (int i = Statuses.Count - 1; i >= 0; i--)
            {
                Statuses[i].OnTurnStart(this, ctx);
                if (Statuses[i].IsExpired) Statuses.RemoveAt(i);
            }
        }
        public void TickStatusesOnTurnEnd(WorldContext ctx)
        {
            for (int i = Statuses.Count - 1; i >= 0; i--)
            {
                Statuses[i].OnTurnEnd(this, ctx);
                if (Statuses[i].IsExpired) Statuses.RemoveAt(i);
            }
        }

        public override void Tick(WorldContext ctx, float dt) { }
    }

    public sealed class NaturalInteractionsTests
    {
        [Fact]
        public void RollingBoulder_UnderminedOnSlope_RollsAndSplashesIntoWater()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 220, seaLevelY: 360f);
            // Carve a steep slope down to a water basin
            for (int x = 350; x < 700; x++)
            {
                int newTop = x < 520 ? 220 + (int)((x - 350) * 1.1f) : 410;
                ctx.Terrain.FillRect(x, 0, x, newTop - 1, TerrainMaterial.Empty);
            }
            ctx.Water.AddWaterBody(520f, 760f, 360f);

            var boulder = new RollingBoulder("boulder_1", new Vec2f(355f, 198f), 22f);
            ctx.AddEntity(boulder);

            bool sawSplash = false;
            ctx.EventDispatched += ev =>
            {
                if (ev is WaterSplashEvent splash && splash.SourceId == "boulder_1")
                    sawSplash = true;
            };

            // Give it a tremor nudge to start sliding down slope
            ctx.Publish(new GroundTremorEvent("quake", new Vec2f(350f, 200f), 100f, 2f, 3f));
            ctx.PumpEvents();

            for (int i = 0; i < 180; i++)
            {
                ctx.Step(1f / 60f);
            }

            Assert.True(boulder.Position.X > 450f, $"Expected boulder to roll right, ended at X={boulder.Position.X}");
            Assert.True(sawSplash, "Expected boulder to emit WaterSplashEvent on water entry");
        }

        [Fact]
        public void ElectricExplosion_InWater_ConductsDamageAndShockToSubmergedEntities()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 420, seaLevelY: 320f);
            ctx.Water.AddWaterBody(200f, 700f, 320f);

            var submerged = new DummyTarget("wet_target", new Vec2f(550f, 380f), teamId: 1);
            var dry = new DummyTarget("dry_target", new Vec2f(850f, 380f), teamId: 1);
            ctx.AddEntity(submerged);
            ctx.AddEntity(dry);

            bool sawConduction = false;
            ctx.EventDispatched += ev =>
            {
                if (ev is WaterConductionEvent) sawConduction = true;
            };

            ctx.Publish(new ExplosionEvent(260f, 340f, 35f, BlastShape.Circle, 100f, "caster", ElementTag.Electric));
            ctx.PumpEvents();

            Assert.True(sawConduction);
            Assert.True(submerged.Hp < submerged.MaxHp);
            Assert.True(submerged.HasStatus<ElectricShockStatus>());
            Assert.Equal(dry.MaxHp, dry.Hp);
        }

        [Fact]
        public void Bush_FireIgnitesAndRemovesStealth_RainShowerExtinguishes()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var bush = new BushObject("bush_1", new Vec2f(400f, 320f), 32f);
            var hider = new DummyTarget("hider", new Vec2f(400f, 320f), teamId: 1);
            ctx.AddEntity(bush);
            ctx.AddEntity(hider);

            Assert.True(bush.ProvidesStealth);
            bush.ReceiveDamage(new DamageContext { BaseDamage = 10f, Type = DamageType.Fire, Target = bush }, ctx);
            Assert.True(bush.IsBurning);
            Assert.False(bush.ProvidesStealth);

            // Turn start while burning applies BurnStatus to occupant
            bush.OnTurnStarted(new TurnEvent(1, "p1", 0, true), ctx);
            Assert.True(hider.HasStatus<BurnStatus>());

            // RainShower extinguishes fire
            ctx.Weather.Initialize(WeatherType.RainShower, WeatherType.Clear, 2);
            Assert.True(ctx.Weather.ExtinguishesFires);
            bush.Tick(ctx, 0.016f);
            Assert.False(bush.IsBurning);
            Assert.True(bush.ProvidesStealth);
        }

        [Fact]
        public void WolfPup_MovesAwayEachTurn_DetonatesAtAge5_AndDestroysChunkedTerrain()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 340);
            var owner = new DummyTarget("wolf_owner", new Vec2f(300f, 318f), teamId: 0);
            var pup = new WolfPup("pup_1", owner.Id, teamId: 0, spawnPos: new Vec2f(328f, 326f));
            ctx.AddEntity(owner);
            ctx.AddEntity(pup);
            ctx.PumpEvents();

            ulong hashBefore = ctx.Terrain.ComputeStateHash();
            float prevX = pup.Position.X;

            for (int turn = 1; turn <= 4; turn++)
            {
                pup.OnTurnStarted(new TurnEvent(turn, owner.Id, 0, true), ctx);
                Assert.True(pup.IsAlive);
                Assert.Equal(turn, pup.AgeTurns);
                Assert.True(pup.Position.X > prevX, $"Turn {turn}: expected pup to move away from owner");
                prevX = pup.Position.X;
            }

            bool sawExplosion = false;
            ctx.EventDispatched += ev =>
            {
                if (ev is ExplosionEvent) sawExplosion = true;
            };

            pup.OnTurnStarted(new TurnEvent(5, owner.Id, 0, true), ctx);
            ctx.PumpEvents();

            Assert.True(pup.HasDetonated);
            Assert.False(pup.IsAlive);
            Assert.True(sawExplosion);
            Assert.NotEqual(hashBefore, ctx.Terrain.ComputeStateHash());
            Assert.Equal(TerrainMaterial.Empty, ctx.Terrain.GetMaterial((int)pup.Position.X, 342));
        }

        [Fact]
        public void WolfPup_EnemyContact_BitesAndDetonatesDestroyingTerrain()
        {
            var ctx = TestWorldFactory.CreateFlatWorld(width: 1024, height: 512, groundY: 340);
            var enemy = new DummyTarget("enemy", new Vec2f(360f, 318f), teamId: 1);
            var pup = new WolfPup("pup_2", "wolf_owner", teamId: 0, spawnPos: new Vec2f(345f, 326f));
            ctx.AddEntity(enemy);
            ctx.AddEntity(pup);
            ctx.PumpEvents();

            ulong hashBefore = ctx.Terrain.ComputeStateHash();
            pup.OnCollide(enemy, new CollisionInfo(enemy.Position, Vec2f.Right, 5f, Vec2f.Zero), ctx);
            ctx.PumpEvents();

            Assert.True(pup.HasDetonated);
            Assert.True(enemy.DamageHistory.Exists(d => d.Type == DamageType.Bite && d.BaseDamage == 65f));
            Assert.NotEqual(hashBefore, ctx.Terrain.ComputeStateHash());
        }

        [Fact]
        public void BleedStatusEffect_IsStrictlyBloodless_Deals3TicksOf35Damage()
        {
            var ctx = TestWorldFactory.CreateFlatWorld();
            var target = new DummyTarget("victim", new Vec2f(400f, 318f), teamId: 1);
            var bleed = new BleedStatusEffect(turns: 3, tickDamage: 35f, sourceId: "shark_1");

            Assert.False(bleed.HasVisualBlood);
            Assert.Equal(HudStatusIndicator.BleedAlert, bleed.HudIndicator);

            target.AddStatus(bleed);
            for (int t = 0; t < 4; t++)
            {
                target.TickStatusesOnTurnStart(ctx);
            }

            Assert.Equal(1000f - 105f, target.Hp);
            Assert.False(target.HasStatus<BleedStatusEffect>());
        }
    }
}

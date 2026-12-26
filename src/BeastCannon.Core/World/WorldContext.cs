using System;
using System.Collections.Generic;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.World
{
    /// <summary>
    /// Pure OOP simulation mediator.
    /// ABSOLUTE INVARIANT: Never checks concrete robot subclasses (no `is ElephantRobot`, no `switch (robot.Type)`).
    /// All interactions emerge via IWorldEvent broadcast and capability interfaces.
    /// </summary>
    public sealed class WorldContext
    {
        private readonly List<WorldEntity> _entities = new List<WorldEntity>();
        private readonly Queue<IWorldEvent> _events = new Queue<IWorldEvent>();
        private readonly List<IWorldEvent> _publishedHistory = new List<IWorldEvent>();

        public ChunkedTerrain Terrain { get; }
        public WaterField Water { get; }
        public WeatherCycle Weather { get; }
        public DeterministicRng Rng { get; }
        public float Gravity { get; set; } = 580f;
        public float Wind { get; set; }
        public float TimeSec { get; private set; }
        public int TurnNumber { get; set; }

        public IReadOnlyList<WorldEntity> Entities => _entities;
        public IReadOnlyList<IWorldEvent> EventHistory => _publishedHistory;

        public event Action<IWorldEvent>? EventDispatched;

        public WorldContext(ChunkedTerrain terrain, WaterField water, DeterministicRng rng, WeatherCycle? weather = null)
        {
            Terrain = terrain;
            Water = water;
            Rng = rng;
            Weather = weather ?? new WeatherCycle();
        }

        public void AddEntity(WorldEntity entity)
        {
            if (FindEntity(entity.Id) == null)
            {
                _entities.Add(entity);
                Publish(new EntitySpawnedEvent(entity.Id, entity.GetType().Name, string.Empty, entity.Position));
            }
        }

        public bool RemoveEntity(string id)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].Id == id)
                {
                    _entities.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public WorldEntity? FindEntity(string? id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].Id == id) return _entities[i];
            }
            return null;
        }

        public List<T> GetEntitiesOf<T>() where T : class
        {
            var result = new List<T>();
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i] is T match)
                {
                    result.Add(match);
                }
            }
            return result;
        }

        public void Publish(IWorldEvent ev)
        {
            _events.Enqueue(ev);
        }

        public void ClearEventHistory()
        {
            _publishedHistory.Clear();
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            TimeSec += dt;

            // Tick all alive entities
            int count = _entities.Count;
            for (int i = 0; i < count; i++)
            {
                var entity = _entities[i];
                if (entity.IsAlive)
                {
                    entity.Tick(this, dt);
                }
            }

            Water.Tick(dt);
            ResolveCollisions();
            PumpEvents();
            PruneDeadNonRosterEntities();
        }

        public void PumpEvents()
        {
            int guard = 0;
            while (_events.Count > 0 && guard < 1024)
            {
                guard++;
                var ev = _events.Dequeue();
                _publishedHistory.Add(ev);
                EventDispatched?.Invoke(ev);

                switch (ev)
                {
                    case GroundTremorEvent tremor:
                        DispatchGroundTremor(tremor);
                        break;

                    case ExplosionEvent explosion:
                        Terrain.ApplyExplosion(explosion);
                        Water.OnTerrainCarved(explosion, Terrain);
                        ResolveExplosionInteractions(explosion);
                        break;

                    case TurnEvent turnEv:
                        DispatchTurnEvent(turnEv);
                        break;

                    case WeatherChangedEvent weatherEv:
                        Water.SetWeatherState(weatherEv.Current, Water.TideAmplitude);
                        break;
                }
            }
        }

        private void DispatchGroundTremor(GroundTremorEvent tremor)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                var entity = _entities[i];
                if (!entity.IsAlive || entity.Id == tremor.SourceId) continue;
                if (entity is IShakable shakable &&
                    Vec2f.Distance(entity.Position, tremor.Origin) <= tremor.Radius)
                {
                    shakable.OnGroundTremor(tremor, this);
                }
            }
        }

        private void DispatchTurnEvent(TurnEvent turnEv)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                var entity = _entities[i];
                if (!entity.IsAlive) continue;
                if (entity is ITurnReactive reactive)
                {
                    if (turnEv.IsTurnStart)
                        reactive.OnTurnStarted(turnEv, this);
                    else
                        reactive.OnTurnEnded(turnEv, this);
                }
            }
        }

        private void ResolveExplosionInteractions(ExplosionEvent explosion)
        {
            var center = new Vec2f(explosion.X, explosion.Y);
            var source = FindEntity(explosion.SourceId);

            // Elemental interaction with WaterField
            if (explosion.Element == ElementTag.Water)
            {
                Water.ExpandOrAddPuddle(explosion.X, explosion.Radius * 1.4f, explosion.Y);
                Water.AddSplash(explosion.X, 90f, this, explosion.SourceId);
                for (int i = 0; i < _entities.Count; i++)
                {
                    var e = _entities[i];
                    if (Vec2f.Distance(e.Position, center) <= explosion.Radius * 1.8f)
                    {
                        if (e is BushObject b) b.Extinguish();
                        if (e is TreeObject t) t.Extinguish();
                    }
                }
            }
            else if (explosion.Element == ElementTag.Electric)
            {
                // Electric conduction across connected water body
                if (Water.TryGetConnectedBodyBounds(explosion.X, out float minX, out float maxX, out float surfY) &&
                    explosion.Y >= surfY - explosion.Radius)
                {
                    float shockDmg = explosion.Damage * 0.55f * Weather.ElectricDamageMultiplier;
                    Publish(new WaterConductionEvent(minX, maxX, shockDmg, explosion.SourceId));
                    for (int i = 0; i < _entities.Count; i++)
                    {
                        var e = _entities[i];
                        if (!e.IsAlive || e.Position.X < minX || e.Position.X > maxX) continue;
                        if (Water.IsSubmerged(e.Position, Terrain) && e is IDamageable dt)
                        {
                            dt.ReceiveDamage(new DamageContext
                            {
                                Source = source,
                                Target = e,
                                BaseDamage = shockDmg,
                                Type = DamageType.Electric
                            }, this);
                            if (e is IStatusAffectable sa)
                            {
                                sa.AddStatus(new ElectricShockStatus(1, 1.15f, explosion.SourceId));
                            }
                        }
                    }
                }
            }

            // Radius damage & knockback
            float effectiveRadius = explosion.Radius * 1.65f;
            for (int i = 0; i < _entities.Count; i++)
            {
                var entity = _entities[i];
                if (!entity.IsAlive) continue;

                float dist = Vec2f.Distance(entity.Position, center);
                float hitDist = effectiveRadius + entity.Radius;
                if (dist > hitDist) continue;

                float falloff = MathF.Max(0.25f, 1f - dist / MathF.Max(1f, hitDist));

                if (entity is IDamageable damageable && explosion.Damage > 0f)
                {
                    var dmgCtx = new DamageContext
                    {
                        Source = source,
                        Target = entity,
                        BaseDamage = explosion.Damage * falloff,
                        Type = explosion.DamageType,
                        IsCritical = explosion.IsCritical
                    };
                    if (source is IOutgoingDamageModifier outMod && explosion.DamageType != DamageType.Explosive)
                    {
                        // Note: Projectile-originated explosions already evaluated outgoing crit/modifier before launch
                        // except status attachments from the attacker (e.g. Shark BleedStatusEffect).
                        var attachProbe = new DamageContext { Source = source, Target = entity, BaseDamage = dmgCtx.BaseDamage, Type = dmgCtx.Type };
                        outMod.ModifyOutgoingDamage(attachProbe, this);
                        for (int s = 0; s < attachProbe.OnHitStatuses.Count; s++)
                        {
                            dmgCtx.OnHitStatuses.Add(attachProbe.OnHitStatuses[s]);
                        }
                    }
                    else if (source is IOutgoingDamageModifier outModExpl)
                    {
                        // Attach status effects (like BleedStatusEffect) without double-rolling Lion crit
                        var attachProbe = new DamageContext { Source = source, Target = entity, BaseDamage = dmgCtx.BaseDamage, Type = dmgCtx.Type };
                        outModExpl.ModifyOutgoingDamage(attachProbe, this);
                        for (int s = 0; s < attachProbe.OnHitStatuses.Count; s++)
                        {
                            dmgCtx.OnHitStatuses.Add(attachProbe.OnHitStatuses[s]);
                        }
                    }
                    damageable.ReceiveDamage(dmgCtx, this);
                }

                if (explosion.Knockback > 0f)
                {
                    Vec2f dir = (entity.Position - center).Normalized();
                    if (dir.LengthSquared < 0.01f) dir = Vec2f.Up;
                    entity.ApplyImpulse(dir * (explosion.Knockback * falloff));
                }
            }
        }

        private void ResolveCollisions()
        {
            int count = _entities.Count;
            for (int i = 0; i < count; i++)
            {
                var a = _entities[i];
                if (!a.IsAlive || !(a is ICollidable colA)) continue;
                var boundsA = colA.GetBounds();

                for (int j = i + 1; j < count; j++)
                {
                    var b = _entities[j];
                    if (!b.IsAlive || !(b is ICollidable colB)) continue;
                    var boundsB = colB.GetBounds();
                    if (!boundsA.Intersects(boundsB)) continue;

                    Vec2f delta = b.Position - a.Position;
                    float dist = delta.Length;
                    float minDist = a.Radius + b.Radius;
                    if (dist > minDist) continue;

                    Vec2f normal = dist > 0.001f ? delta / dist : Vec2f.Right;
                    float penetration = minDist - dist;
                    Vec2f contact = a.Position + normal * a.Radius;
                    Vec2f relVel = b.Velocity - a.Velocity;

                    colA.OnCollide(b, new CollisionInfo(contact, normal, penetration, relVel), this);
                    colB.OnCollide(a, new CollisionInfo(contact, -normal, penetration, -relVel), this);
                }
            }
        }

        private void PruneDeadNonRosterEntities()
        {
            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                var e = _entities[i];
                if (!e.IsAlive && (e is Entities.Projectiles.Projectile || e is Entities.Summons.WolfPup))
                {
                    _entities.RemoveAt(i);
                }
            }
        }

        public ulong ComputeDeterministicHash()
        {
            ulong h = Terrain.ComputeStateHash();
            h = (h ^ Rng.ComputeStateHash()) * 1099511628211UL;
            return h;
        }
    }
}

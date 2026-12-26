using System;
using System.Collections.Generic;
using BeastCannon.Core.Entities.Projectiles;
using BeastCannon.Core.Environment;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Robots
{
    public enum ConsumableItemType
    {
        RepairKit = 0,
        DoubleShot = 1,
        PowerUp = 2,
        Teleport = 3,
        WindShift = 4,
        WaterBomb = 5
    }

    public abstract class AnimalRobot : WorldEntity,
        ICollidable,
        IDamageable,
        IShakable,
        ITurnReactive,
        IGrabbable,
        IStatusAffectable,
        IVisibilityProvider,
        IOutgoingDamageModifier,
        IIncomingDamageModifier
    {
        public RobotDefinition Definition { get; }
        public string SpeciesId => Definition.Id;
        public string PlayerName { get; set; }
        public HabitatType Habitat => Definition.Habitat;

        public float Hp { get; protected set; }
        public float MaxHp => Definition.MaxHp;
        public float Fuel { get; protected set; }
        public virtual float EffectiveMaxFuel => Definition.MaxFuel;
        public virtual float EffectiveMoveSpeed => Definition.MoveSpeed;
        public virtual float EffectiveMaxSlopeDeg => Definition.MaxSlopeDeg;
        public virtual float EffectiveSlopeFuelPenalty => Definition.SlopeFuelPenalty;
        public virtual float MinAimAngleDeg => Definition.MinAimAngleDeg;
        public virtual float MaxAimAngleDeg => Definition.MaxAimAngleDeg;
        public virtual float StepClimbHeight => Definition.StepClimbHeight;

        public float AimAngleDeg { get; protected set; } = 35f;
        public float LastPowerRatio { get; protected set; } = 0.5f;
        public float UltimateGauge { get; protected set; }
        public bool IsSubmerged { get; protected set; }
        public bool IsGrounded { get; protected set; }
        public bool IsInBush { get; protected set; }
        public bool IsDoubleShotArmed { get; set; }
        public bool IsGrabbed { get; private set; }
        public string? GrabbedById { get; private set; }
        public bool WasThrown { get; protected set; }
        public float CurrentSlopeDeg { get; protected set; }
        public int ConsecutiveTimeouts { get; set; }
        public bool IsAiControlled { get; set; }

        public RobotMotionState Motion { get; } = new RobotMotionState();
        public int[] WeaponCooldowns { get; } = new int[3];
        public List<ConsumableItemType> Inventory { get; } = new List<ConsumableItemType>
        {
            ConsumableItemType.RepairKit,
            ConsumableItemType.DoubleShot,
            ConsumableItemType.PowerUp
        };

        private readonly List<StatusEffect> _statuses = new List<StatusEffect>();
        private float _gaitDistAccum;
        private int _projectileCounter;

        public IReadOnlyList<StatusEffect> Statuses => _statuses;
        public bool HasBleedAlert => HasStatus<BleedStatusEffect>();
        public virtual bool CanBeGrabbed => IsAlive && !IsGrabbed;

        protected AnimalRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, spawnPos, definition.Radius, teamId)
        {
            Definition = definition;
            PlayerName = string.IsNullOrEmpty(playerName) ? definition.DisplayName : playerName;
            Hp = definition.MaxHp;
            Fuel = definition.MaxFuel;
            AimAngleDeg = System.Math.Clamp(35f, definition.MinAimAngleDeg, definition.MaxAimAngleDeg);
        }

        public Bounds2D GetBounds() => Bounds2D.FromCenterRadius(Position, Radius);

        public virtual bool CanMove => IsAlive && !IsGrabbed && Fuel > 0.1f;

        /// <summary>Moves robot horizontally along terrain respecting slope limits, fuel, and habitat rules.</summary>
        public virtual float Move(float direction, float desiredDistancePx, WorldContext ctx)
        {
            if (!CanMove || MathF.Abs(direction) < 0.001f || desiredDistancePx <= 0.01f)
            {
                Motion.Locomotion = ResolveIdleLocomotion();
                return 0f;
            }

            float dirSign = direction >= 0f ? 1f : -1f;
            Motion.FacingSign = dirSign;
            FacingAngleDeg = dirSign >= 0f ? 0f : 180f;

            float movedTotal = 0f;
            float remaining = desiredDistancePx;
            const float microStep = 2f;

            while (remaining > 0.05f && Fuel > 0.05f && IsAlive)
            {
                float stepDist = MathF.Min(microStep, remaining);
                float nextX = System.Math.Clamp(Position.X + dirSign * stepDist, Radius, ctx.Terrain.Width - Radius);
                float actualDx = nextX - Position.X;
                if (MathF.Abs(actualDx) < 0.01f) break;

                if (!TryAdvancePosition(dirSign, nextX, MathF.Abs(actualDx), ctx, out float fuelCost))
                {
                    break;
                }

                Fuel = MathF.Max(0f, Fuel - fuelCost);
                movedTotal += MathF.Abs(actualDx);
                remaining -= stepDist;

                AdvanceGait(MathF.Abs(actualDx), ctx);
                OnMovedStep(actualDx, ctx);
            }

            if (movedTotal > 0.05f)
            {
                OnAfterMoved(movedTotal, ctx);
            }
            else
            {
                Motion.Locomotion = ResolveIdleLocomotion();
            }

            return movedTotal;
        }

        protected virtual bool TryAdvancePosition(float dirSign, float nextX, float stepPx, WorldContext ctx, out float fuelCost)
        {
            var nextSupport = ctx.Terrain.SampleSupport(new Vec2f(nextX, Position.Y), Radius);
            float climbDelta = (Position.Y + Radius) - nextSupport.GroundY;

            if (nextSupport.IsGrounded && climbDelta > StepClimbHeight)
            {
                fuelCost = 0f;
                return false;
            }
            if (nextSupport.IsGrounded && climbDelta > 0f && nextSupport.SlopeDeg > EffectiveMaxSlopeDeg)
            {
                fuelCost = 0f;
                return false;
            }

            float matFactor = ChunkedTerrain.GetFuelMultiplierForMaterial(nextSupport.Material);
            float slopeFactor = climbDelta > 0f ? (1f + (nextSupport.SlopeDeg / 60f) * EffectiveSlopeFuelPenalty) : 1f;
            float submergeFactor = (IsSubmerged && Habitat == HabitatType.Land) ? 1.50f : (IsSubmerged && Habitat == HabitatType.Amphibious ? 0.80f : 1.0f);

            fuelCost = stepPx * Definition.FuelPerPx * matFactor * slopeFactor * submergeFactor;
            if (Fuel < fuelCost * 0.25f)
            {
                return false;
            }

            float newY = nextSupport.IsGrounded ? (nextSupport.GroundY - Radius) : Position.Y;
            Position = new Vec2f(nextX, newY);
            CurrentSlopeDeg = nextSupport.SlopeDeg;
            Motion.BodyPitchDeg = nextSupport.IsGrounded
                ? System.Math.Clamp(MathF.Atan2(nextSupport.Normal.X, -nextSupport.Normal.Y) * (180f / MathF.PI), -45f, 45f)
                : 0f;
            return true;
        }

        protected virtual void AdvanceGait(float movedPx, WorldContext ctx)
        {
            Motion.Locomotion = IsSubmerged && Habitat == HabitatType.Aquatic ? LocomotionMode.Swim : LocomotionMode.Walk;
            Motion.GaitPhase = (Motion.GaitPhase + movedPx * 0.085f) % (MathF.PI * 2f);
            _gaitDistAccum += movedPx;
            if (_gaitDistAccum >= 18f)
            {
                _gaitDistAccum -= 18f;
                ctx.Publish(new GaitStepEvent(Id, SpeciesId, Position, Motion.GaitPhase, 18f, Motion.Locomotion.ToString().ToLowerInvariant()));
            }
        }

        protected virtual void OnMovedStep(float movedPx, WorldContext ctx) { }

        protected virtual void OnAfterMoved(float totalMovedPx, WorldContext ctx) { }

        protected virtual LocomotionMode ResolveIdleLocomotion()
        {
            if (Motion.ShellRetracted) return LocomotionMode.ShellRetracted;
            if (Motion.IsAirborne) return LocomotionMode.Fly;
            if (Motion.IsBurrowed) return LocomotionMode.Burrow;
            if (IsSubmerged && Habitat == HabitatType.Aquatic) return LocomotionMode.Swim;
            return LocomotionMode.Idle;
        }

        public virtual void Aim(float angleDeg, float? facingSign = null)
        {
            if (facingSign.HasValue)
            {
                Motion.FacingSign = facingSign.Value >= 0f ? 1f : -1f;
                FacingAngleDeg = Motion.FacingSign >= 0f ? 0f : 180f;
            }
            float minAngle = IsSubmerged && Habitat == HabitatType.Land ? MathF.Max(0f, MinAimAngleDeg) : MinAimAngleDeg;
            AimAngleDeg = System.Math.Clamp(angleDeg, minAngle, MaxAimAngleDeg);
        }

        public Vec2f GetMuzzlePosition()
        {
            float worldAngle = Motion.FacingSign >= 0f ? AimAngleDeg : (180f - AimAngleDeg);
            return Position + Vec2f.FromAngleDeg(worldAngle, Radius + 10f);
        }

        public virtual List<Projectile> FireWeapon(WeaponSlotType slot, float powerRatio, WorldContext ctx)
        {
            var fired = new List<Projectile>();
            if (!IsAlive || IsGrabbed) return fired;

            int slotIdx = (int)slot;
            if (WeaponCooldowns[slotIdx] > 0) return fired;

            WeaponConfig weapon = Definition.GetWeapon(slot);
            if (weapon.RequiresFullGauge && UltimateGauge < 100f) return fired;

            float clampedPower = System.Math.Clamp(powerRatio, 0.08f, 1.0f);
            LastPowerRatio = clampedPower;

            int shots = weapon.ProjectileCount;
            float dmgMultiplier = 1f;
            if (IsDoubleShotArmed && slot == WeaponSlotType.Basic)
            {
                shots = System.Math.Max(shots, 2);
                dmgMultiplier = 0.75f;
                IsDoubleShotArmed = false;
            }

            if (weapon.RequiresFullGauge) UltimateGauge = 0f;
            if (weapon.CooldownTurns > 0) WeaponCooldowns[slotIdx] = weapon.CooldownTurns;

            Motion.RecoilAmount = 1.0f;
            float worldBaseAngle = Motion.FacingSign >= 0f ? AimAngleDeg : (180f - AimAngleDeg);

            for (int i = 0; i < shots; i++)
            {
                float spreadOffset = shots > 1 ? ((i - (shots - 1) * 0.5f) * weapon.SpreadDeg) : 0f;
                float launchAngle = worldBaseAngle + spreadOffset;
                float speed = Definition.MaxLaunchSpeed * clampedPower * weapon.ProjectileSpeedScale;
                Vec2f vel = Vec2f.FromAngleDeg(launchAngle, speed);
                Vec2f muzzle = GetMuzzlePosition();

                // Evaluate outgoing damage modifier (e.g., Lion crit, PowerUp status)
                var preDmg = new DamageContext
                {
                    Source = this,
                    BaseDamage = weapon.Damage * dmgMultiplier,
                    Type = weapon.Element == ElementTag.Fire ? DamageType.Fire
                        : weapon.Element == ElementTag.Electric ? DamageType.Electric
                        : DamageType.Explosive
                };
                ModifyOutgoingDamage(preDmg, ctx);

                var proj = CreateProjectile(weapon, muzzle, vel, preDmg, ctx);
                proj.TrajectoryVisibleToAll = true;
                ctx.AddEntity(proj);
                fired.Add(proj);

                ctx.Publish(new ProjectileFiredEvent(proj.Id, Id, slot.ToString().ToLowerInvariant(), muzzle, vel, proj.TrajectoryVisibleToAll, proj.Element));
            }

            EmitRoar("attack", ctx, 0.85f);
            return fired;
        }

        protected virtual Projectile CreateProjectile(WeaponConfig weapon, Vec2f muzzle, Vec2f vel, DamageContext preDmg, WorldContext ctx)
        {
            _projectileCounter++;
            return new Projectile(
                id: $"{Id}_p_{_projectileCounter}",
                ownerId: Id,
                teamId: TeamId,
                position: muzzle,
                initialVelocity: vel,
                damage: preDmg.FinalDamage,
                blastRadius: weapon.BlastRadius,
                blastShape: weapon.BlastShape,
                element: weapon.Element,
                weaponSlot: weapon.Slot.ToString().ToLowerInvariant(),
                knockback: weapon.Knockback,
                isCritical: preDmg.IsCritical);
        }

        public virtual bool UseItem(ConsumableItemType item, WorldContext ctx, Vec2f? targetPos = null)
        {
            if (!IsAlive || !Inventory.Contains(item)) return false;

            switch (item)
            {
                case ConsumableItemType.RepairKit:
                    Hp = MathF.Min(MaxHp, Hp + MaxHp * 0.25f);
                    break;
                case ConsumableItemType.DoubleShot:
                    IsDoubleShotArmed = true;
                    break;
                case ConsumableItemType.PowerUp:
                    AddStatus(new PowerUpStatus(1, 1.30f, Id));
                    break;
                case ConsumableItemType.Teleport:
                    if (!targetPos.HasValue) return false;
                    Position = new Vec2f(
                        System.Math.Clamp(targetPos.Value.X, Radius, ctx.Terrain.Width - Radius),
                        System.Math.Clamp(targetPos.Value.Y, Radius, ctx.Terrain.AbyssY - Radius));
                    Velocity = Vec2f.Zero;
                    break;
                case ConsumableItemType.WindShift:
                    ctx.Wind = MathF.Abs(ctx.Wind) < 1f ? 0f : -ctx.Wind;
                    break;
                case ConsumableItemType.WaterBomb:
                    Vec2f drop = targetPos ?? (Position + new Vec2f(Motion.FacingSign * 120f, 0f));
                    ctx.Water.ExpandOrAddPuddle(drop.X, 65f, drop.Y);
                    ctx.Water.AddSplash(drop.X, 85f, ctx, Id);
                    // Extinguish nearby burning props
                    for (int i = 0; i < ctx.Entities.Count; i++)
                    {
                        var e = ctx.Entities[i];
                        if (Vec2f.Distance(e.Position, drop) <= 105f)
                        {
                            if (e is BushObject bush) bush.Extinguish();
                            if (e is TreeObject tree) tree.Extinguish();
                        }
                    }
                    break;
                default:
                    return false;
            }

            Inventory.Remove(item);
            return true;
        }

        /// <summary>Context-sensitive central gear button action (overridden by Turtle, Eagle, Mole, Leopard, Crocodile, etc.).</summary>
        public virtual bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            EmitRoar("special", ctx, 1.0f);
            return false;
        }

        public virtual void EmitRoar(string trigger, WorldContext ctx, float intensity = 1.0f)
        {
            Motion.TriggerRoar(Definition.RoarEventName, Definition.RoarDurationSec);
            ctx.Publish(new RoarEvent(Id, SpeciesId, Definition.RoarEventName, trigger, Position, Definition.RoarDurationSec, intensity));
        }

        public virtual void AddUltimateGauge(float amount)
        {
            UltimateGauge = System.Math.Clamp(UltimateGauge + amount, 0f, 100f);
        }

        public virtual void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx)
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                _statuses[i].ModifyOutgoingDamage(dmg, ctx);
            }
        }

        public virtual void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx)
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                _statuses[i].ModifyIncomingDamage(dmg, ctx);
            }
        }

        public virtual void ReceiveDamage(DamageContext dmg, WorldContext ctx)
        {
            if (!IsAlive) return;

            ModifyIncomingDamage(dmg, ctx);
            float amount = dmg.FinalDamage;
            Hp = MathF.Max(0f, Hp - amount);

            // Apply attached statuses (e.g., Shark BleedStatusEffect — BLOODLESS!)
            for (int i = 0; i < dmg.OnHitStatuses.Count; i++)
            {
                var st = dmg.OnHitStatuses[i];
                AddStatus(st);
                st.OnApplied(this, ctx);
                ctx.Publish(new StatusAppliedEvent(Id, st.SourceId, st.StatusId, st.RemainingTurns, st.HasVisualBlood, st.HudIndicator.ToString()));
            }

            AddUltimateGauge(amount * 0.12f);
            if (dmg.Source is AnimalRobot attacker)
            {
                attacker.AddUltimateGauge(amount * 0.18f);
            }

            ctx.Publish(new DamageDealtEvent(dmg.Source?.Id ?? "", Id, amount, dmg.Type, dmg.IsCritical, Hp, Position));

            if (Hp <= 0f)
            {
                IsAlive = false;
            }
        }

        public virtual void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx)
        {
            if (!IsAlive || tremor.SourceId == Id || Motion.IsAirborne || Motion.IsBurrowed) return;
            float dx = ctx.Rng.Range(tremor.ShiftMin, tremor.ShiftMax);
            Position = new Vec2f(System.Math.Clamp(Position.X + dx, Radius, ctx.Terrain.Width - Radius), Position.Y);
            // Re-evaluate support so slope tilt, slipping, falling, or submerging emerges naturally.
            var support = ctx.Terrain.SampleSupport(Position, Radius);
            IsGrounded = support.IsGrounded;
            CurrentSlopeDeg = support.SlopeDeg;
            if (support.IsGrounded)
            {
                Position = new Vec2f(Position.X, support.GroundY - Radius);
                Motion.BodyPitchDeg = System.Math.Clamp(MathF.Atan2(support.Normal.X, -support.Normal.Y) * (180f / MathF.PI), -45f, 45f);
            }
            else
            {
                Motion.BodyPitchDeg = 0f;
            }
        }

        public virtual void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx) { }

        public virtual void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            if (!IsAlive) return;
            if (ev.ActivePlayerId != Id) return;

            Fuel = EffectiveMaxFuel;
            for (int i = 0; i < WeaponCooldowns.Length; i++)
            {
                if (WeaponCooldowns[i] > 0) WeaponCooldowns[i]--;
            }

            TickStatusesOnTurnStart(ctx);
            SyncMotionFlags();
            EmitRoar("turn_start", ctx, 0.7f);
        }

        public virtual void OnTurnEnded(TurnEvent ev, WorldContext ctx)
        {
            if (!IsAlive) return;
            if (ev.ActivePlayerId != Id) return;

            // Habitat water/dry-land checks
            if (IsSubmerged && Habitat == HabitatType.Land && !HasStatus<SubmergeStatus>())
            {
                AddStatus(new SubmergeStatus(1, 0.08f));
            }
            if (!IsSubmerged && Habitat == HabitatType.Aquatic && !HasStatus<DryLandStatus>())
            {
                AddStatus(new DryLandStatus(1, Definition.GetParam("dryLandDamage", 45f)));
            }

            TickStatusesOnTurnEnd(ctx);
            SyncMotionFlags();
        }

        public virtual void OnGrabbed(WorldEntity grabber)
        {
            IsGrabbed = true;
            GrabbedById = grabber.Id;
            Velocity = Vec2f.Zero;
        }

        public virtual void OnSwungAndThrown(Vec2f throwVelocity, WorldContext ctx)
        {
            IsGrabbed = false;
            GrabbedById = null;
            WasThrown = true;
            Velocity = throwVelocity;
            IsGrounded = false;
        }

        public void AddStatus(StatusEffect effect)
        {
            // Refresh existing same-type status rather than stacking unbounded duplicates
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i].StatusId == effect.StatusId)
                {
                    _statuses.RemoveAt(i);
                }
            }
            _statuses.Add(effect);
            SyncMotionFlags();
        }

        public void RemoveStatus<T>() where T : StatusEffect
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i] is T)
                {
                    _statuses.RemoveAt(i);
                }
            }
            SyncMotionFlags();
        }

        public bool HasStatus<T>() where T : StatusEffect
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (_statuses[i] is T && !_statuses[i].IsExpired) return true;
            }
            return false;
        }

        public T? GetStatus<T>() where T : StatusEffect
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (_statuses[i] is T t && !t.IsExpired) return t;
            }
            return null;
        }

        public void TickStatusesOnTurnStart(WorldContext ctx)
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                var st = _statuses[i];
                st.OnTurnStart(this, ctx);
                if (st.IsExpired) _statuses.RemoveAt(i);
            }
            SyncMotionFlags();
        }

        public void TickStatusesOnTurnEnd(WorldContext ctx)
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                var st = _statuses[i];
                st.OnTurnEnd(this, ctx);
                if (st.IsExpired) _statuses.RemoveAt(i);
            }
            SyncMotionFlags();
        }

        public virtual VisibilityState GetVisibilityFor(int viewerTeamId)
        {
            if (viewerTeamId == TeamId && TeamId >= 0) return VisibilityState.Visible;
            var stealth = GetStatus<StealthStatus>();
            if (stealth != null && !stealth.IsExpired)
            {
                return stealth.IsFullCamouflage ? VisibilityState.Hidden : VisibilityState.SemiHidden;
            }
            if (IsInBush) return VisibilityState.SemiHidden;
            return VisibilityState.Visible;
        }

        protected void SyncMotionFlags()
        {
            Motion.HasBleedAlert = HasStatus<BleedStatusEffect>();
            Motion.IsCamouflaged = HasStatus<StealthStatus>();
            Motion.IsInBush = IsInBush;
        }

        public override void Tick(WorldContext ctx, float dt)
        {
            if (!IsAlive || dt <= 0f) return;

            Motion.Tick(dt);

            // Periodic natural idle vocalization / roar
            if (!Motion.IsRoaring && Motion.TimeSinceLastRoarSec >= Definition.RoarIntervalSec)
            {
                if (ctx.Rng.Chance(0.35f))
                {
                    EmitRoar("idle", ctx, 0.55f);
                }
                else
                {
                    Motion.TimeSinceLastRoarSec = Definition.RoarIntervalSec * 0.5f;
                }
            }

            if (IsGrabbed) return;

            // Physics gravity / ground settlement (unless airborne/burrowed)
            if (!Motion.IsAirborne && !Motion.IsBurrowed)
            {
                var support = ctx.Terrain.SampleSupport(Position, Radius);
                if (!support.IsGrounded || Velocity.Y < 0f)
                {
                    IsGrounded = false;
                    Velocity = new Vec2f(Velocity.X, Velocity.Y + ctx.Gravity * dt);
                    Position = new Vec2f(
                        System.Math.Clamp(Position.X + Velocity.X * dt, Radius, ctx.Terrain.Width - Radius),
                        Position.Y + Velocity.Y * dt);

                    var after = ctx.Terrain.SampleSupport(Position, Radius);
                    if (after.IsGrounded && Velocity.Y >= 0f)
                    {
                        float impactSpeed = Velocity.Y;
                        Position = new Vec2f(Position.X, after.GroundY - Radius);
                        Velocity = new Vec2f(Velocity.X * 0.5f, 0f);
                        IsGrounded = true;
                        CurrentSlopeDeg = after.SlopeDeg;
                        OnLanded(impactSpeed, ctx);
                    }
                }
                else
                {
                    IsGrounded = true;
                    Position = new Vec2f(Position.X, support.GroundY - Radius);
                    CurrentSlopeDeg = support.SlopeDeg;
                    Motion.BodyPitchDeg = System.Math.Clamp(MathF.Atan2(support.Normal.X, -support.Normal.Y) * (180f / MathF.PI), -45f, 45f);
                    if (MathF.Abs(Velocity.X) > 1f)
                    {
                        Position = new Vec2f(
                            System.Math.Clamp(Position.X + Velocity.X * dt, Radius, ctx.Terrain.Width - Radius),
                            Position.Y);
                        Velocity = new Vec2f(Velocity.X * MathF.Pow(0.82f, dt * 60f), 0f);
                    }
                    else
                    {
                        Velocity = Vec2f.Zero;
                    }
                }
            }

            // Submerge & bush state refresh
            bool nowSubmerged = ctx.Water.IsSubmerged(Position, ctx.Terrain);
            if (nowSubmerged && !IsSubmerged)
            {
                ctx.Water.AddSplash(Position.X, 40f, ctx, Id);
            }
            IsSubmerged = nowSubmerged;

            bool inBush = false;
            for (int i = 0; i < ctx.Entities.Count; i++)
            {
                if (ctx.Entities[i] is BushObject bush && bush.ProvidesStealth && bush.ContainsEntity(this))
                {
                    inBush = true;
                    break;
                }
            }
            IsInBush = inBush;

            // Abyss out-of-bounds elimination
            if (Position.Y > ctx.Terrain.AbyssY + Radius)
            {
                Hp = 0f;
                IsAlive = false;
            }

            SyncMotionFlags();
        }

        protected virtual void OnLanded(float impactSpeed, WorldContext ctx)
        {
            if (WasThrown && impactSpeed > 180f)
            {
                float fallDmg = (impactSpeed - 140f) * 0.14f;
                ReceiveDamage(new DamageContext { BaseDamage = fallDmg, Type = DamageType.Fall, Target = this }, ctx);
            }
            WasThrown = false;
        }
    }
}

using BeastCannon.Core.Entities.Projectiles;
using BeastCannon.Core.Math;
using BeastCannon.Core.Match;
using BeastCannon.Core.Status;
using BeastCannon.Core.World;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.Entities.Robots
{
    /// <summary>
    /// Stealth disruptor that automatically activates camouflage at turn start
    /// and breaks stealth immediately upon moving. Fired projectile trajectories remain
    /// visible to all teams so opponents can deduce Chameleon's location.
    /// </summary>
    public sealed class ChameleonRobot : AnimalRobot
    {
        public bool IsCamouflaged => HasStatus<StealthStatus>();

        public ChameleonRobot(string id, RobotDefinition definition, Vec2f spawnPos, int teamId, string playerName = "")
            : base(id, definition, spawnPos, teamId, playerName)
        {
        }

        public void SetStealth(bool active, WorldContext? ctx = null)
        {
            if (active)
            {
                AddStatus(new StealthStatus(turns: 2, isFullCamouflage: true, sourceId: Id));
                if (ctx != null)
                {
                    ctx.Publish(new StatusAppliedEvent(Id, Id, "stealth", 2, false, HudStatusIndicator.StealthIcon.ToString()));
                }
            }
            else
            {
                RemoveStatus<StealthStatus>();
            }
            SyncMotionFlags();
        }

        public override void OnTurnStarted(TurnEvent ev, WorldContext ctx)
        {
            base.OnTurnStarted(ev, ctx);
            if (!IsAlive || ev.ActivePlayerId != Id) return;
            SetStealth(true, ctx);
        }

        protected override void OnMovedStep(float movedPx, WorldContext ctx)
        {
            if (IsCamouflaged)
            {
                SetStealth(false, ctx);
                EmitRoar("uncloak_click", ctx, 0.5f);
            }
        }

        public override VisibilityState GetVisibilityFor(int viewerTeamId)
        {
            if (viewerTeamId == TeamId && TeamId >= 0) return VisibilityState.Visible;
            if (IsCamouflaged) return VisibilityState.Hidden;
            return base.GetVisibilityFor(viewerTeamId);
        }

        protected override Projectile CreateProjectile(WeaponConfig weapon, Vec2f muzzle, Vec2f vel, DamageContext preDmg, WorldContext ctx)
        {
            var proj = base.CreateProjectile(weapon, muzzle, vel, preDmg, ctx);
            proj.TrajectoryVisibleToAll = true;
            return proj;
        }

        public override bool TriggerContextAction(WorldContext ctx, Vec2f? targetDir = null)
        {
            EmitRoar("tongue_flick", ctx, 0.7f);
            return true;
        }
    }
}

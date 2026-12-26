using BeastCannon.Core.Math;
using BeastCannon.Core.World.Interfaces;

namespace BeastCannon.Core.World
{
    public abstract class WorldEntity
    {
        public string Id { get; }
        public Vec2f Position { get; set; }
        public Vec2f Velocity { get; set; }
        public float FacingAngleDeg { get; set; }
        public float Radius { get; set; } = 20f;
        public bool IsAlive { get; set; } = true;
        public int TeamId { get; set; } = -1;

        protected WorldEntity(string id, Vec2f position, float radius = 20f, int teamId = -1)
        {
            Id = id;
            Position = position;
            Radius = radius;
            TeamId = teamId;
        }

        public abstract void Tick(WorldContext ctx, float dt);

        public virtual void ApplyImpulse(Vec2f delta)
        {
            Velocity = Velocity + delta;
        }

        public virtual Bounds2D GetDefaultBounds()
        {
            return Bounds2D.FromCenterRadius(Position, Radius);
        }
    }
}

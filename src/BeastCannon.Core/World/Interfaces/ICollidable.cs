using BeastCannon.Core.Math;

namespace BeastCannon.Core.World.Interfaces
{
    public sealed class CollisionInfo
    {
        public Vec2f ContactPoint { get; set; }
        public Vec2f Normal { get; set; }
        public float Penetration { get; set; }
        public Vec2f RelativeVelocity { get; set; }

        public CollisionInfo() { }

        public CollisionInfo(Vec2f contactPoint, Vec2f normal, float penetration, Vec2f relativeVelocity)
        {
            ContactPoint = contactPoint;
            Normal = normal;
            Penetration = penetration;
            RelativeVelocity = relativeVelocity;
        }
    }

    public interface ICollidable
    {
        Bounds2D GetBounds();
        void OnCollide(WorldEntity other, CollisionInfo info, WorldContext ctx);
    }
}

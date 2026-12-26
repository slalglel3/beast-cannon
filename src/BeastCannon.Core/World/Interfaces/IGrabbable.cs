using BeastCannon.Core.Math;

namespace BeastCannon.Core.World.Interfaces
{
    public interface IGrabbable
    {
        bool CanBeGrabbed { get; }
        void OnGrabbed(WorldEntity grabber);
        void OnSwungAndThrown(Vec2f throwVelocity, WorldContext ctx);
    }
}

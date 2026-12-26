namespace BeastCannon.Core.World.Interfaces
{
    public interface IShakable
    {
        void OnGroundTremor(GroundTremorEvent tremor, WorldContext ctx);
    }
}

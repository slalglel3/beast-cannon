using BeastCannon.Core.Terrain;

namespace BeastCannon.Core.World.Interfaces
{
    public interface ITerrainModifier
    {
        void ModifyTerrain(ChunkedTerrain terrain);
    }
}

using BeastCannon.Core.Math;

namespace BeastCannon.Core.Terrain
{
    public enum TerrainMaterial : byte
    {
        Empty = 0,
        Soil = 1,
        Rock = 2,
        Mud = 3,
        Moss = 4,
        Bedrock = 5
    }

    public enum BlastShape : byte
    {
        Circle = 0,
        EllipseWide = 1,
        EllipseTall = 2,
        Directional = 3
    }

    public enum ElementTag : byte
    {
        Kinetic = 0,
        Explosive = 1,
        Fire = 2,
        Water = 3,
        Electric = 4,
        Pierce = 5
    }

    public readonly struct SupportSample
    {
        public bool IsGrounded { get; }
        public float GroundY { get; }
        public Vec2f Normal { get; }
        public float SlopeDeg { get; }
        public TerrainMaterial Material { get; }
        public bool IsOverAbyss { get; }

        public SupportSample(bool isGrounded, float groundY, Vec2f normal, float slopeDeg, TerrainMaterial material, bool isOverAbyss)
        {
            IsGrounded = isGrounded;
            GroundY = groundY;
            Normal = normal;
            SlopeDeg = slopeDeg;
            Material = material;
            IsOverAbyss = isOverAbyss;
        }
    }

    public sealed class TerrainMapConfig
    {
        public string MapId { get; set; } = "emerald_cliff";
        public string DisplayName { get; set; } = "Emerald Cliff";
        public int Width { get; set; } = 1536;
        public int Height { get; set; } = 768;
        public int Seed { get; set; } = 1337;
        public float BaseWaterLevelY { get; set; } = 590f;
        public float TideAmplitude { get; set; } = 36f;
        public float AbyssY { get; set; } = 760f;
    }
}

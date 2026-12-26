using System;

namespace BeastCannon.Core.Math
{
    public struct Bounds2D : IEquatable<Bounds2D>
    {
        public float MinX { get; set; }
        public float MinY { get; set; }
        public float MaxX { get; set; }
        public float MaxY { get; set; }

        public Bounds2D(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public float Width => MathF.Max(0f, MaxX - MinX);
        public float Height => MathF.Max(0f, MaxY - MinY);
        public Vec2f Center => new Vec2f((MinX + MaxX) * 0.5f, (MinY + MaxY) * 0.5f);

        public static Bounds2D FromCenterRadius(Vec2f center, float radius)
        {
            return new Bounds2D(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius);
        }

        public static Bounds2D FromCenterSize(Vec2f center, float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            return new Bounds2D(center.X - hw, center.Y - hh, center.X + hw, center.Y + hh);
        }

        public bool Contains(Vec2f point)
        {
            return point.X >= MinX && point.X <= MaxX && point.Y >= MinY && point.Y <= MaxY;
        }

        public bool Intersects(Bounds2D other)
        {
            return MinX <= other.MaxX && MaxX >= other.MinX &&
                   MinY <= other.MaxY && MaxY >= other.MinY;
        }

        public Bounds2D Expand(float margin)
        {
            return new Bounds2D(MinX - margin, MinY - margin, MaxX + margin, MaxY + margin);
        }

        public bool Equals(Bounds2D other)
        {
            return MathF.Abs(MinX - other.MinX) <= 1e-5f &&
                   MathF.Abs(MinY - other.MinY) <= 1e-5f &&
                   MathF.Abs(MaxX - other.MaxX) <= 1e-5f &&
                   MathF.Abs(MaxY - other.MaxY) <= 1e-5f;
        }

        public override bool Equals(object? obj) => obj is Bounds2D other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(MinX, MinY, MaxX, MaxY);

        public override string ToString() => $"[{MinX:0.##},{MinY:0.##} -> {MaxX:0.##},{MaxY:0.##}]";
    }
}

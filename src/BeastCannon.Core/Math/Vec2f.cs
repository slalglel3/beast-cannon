using System;

namespace BeastCannon.Core.Math
{
    public struct Vec2f : IEquatable<Vec2f>
    {
        public float X { get; set; }
        public float Y { get; set; }

        public Vec2f(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static readonly Vec2f Zero = new Vec2f(0f, 0f);
        public static readonly Vec2f Up = new Vec2f(0f, -1f);
        public static readonly Vec2f Down = new Vec2f(0f, 1f);
        public static readonly Vec2f Left = new Vec2f(-1f, 0f);
        public static readonly Vec2f Right = new Vec2f(1f, 0f);

        public float LengthSquared => X * X + Y * Y;
        public float Length => MathF.Sqrt(LengthSquared);

        public Vec2f Normalized()
        {
            float len = Length;
            if (len <= 1e-6f)
            {
                return Zero;
            }
            return new Vec2f(X / len, Y / len);
        }

        public static float Dot(Vec2f a, Vec2f b) => a.X * b.X + a.Y * b.Y;

        public static float DistanceSquared(Vec2f a, Vec2f b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        public static float Distance(Vec2f a, Vec2f b) => MathF.Sqrt(DistanceSquared(a, b));

        public static Vec2f Lerp(Vec2f a, Vec2f b, float t)
        {
            return new Vec2f(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        public static Vec2f FromAngleDeg(float angleDeg, float magnitude = 1f)
        {
            float rad = angleDeg * (MathF.PI / 180f);
            return new Vec2f(MathF.Cos(rad) * magnitude, -MathF.Sin(rad) * magnitude);
        }

        public static float ToAngleDeg(Vec2f dir)
        {
            return MathF.Atan2(-dir.Y, dir.X) * (180f / MathF.PI);
        }

        public static Vec2f operator +(Vec2f a, Vec2f b) => new Vec2f(a.X + b.X, a.Y + b.Y);
        public static Vec2f operator -(Vec2f a, Vec2f b) => new Vec2f(a.X - b.X, a.Y - b.Y);
        public static Vec2f operator -(Vec2f a) => new Vec2f(-a.X, -a.Y);
        public static Vec2f operator *(Vec2f a, float s) => new Vec2f(a.X * s, a.Y * s);
        public static Vec2f operator *(float s, Vec2f a) => new Vec2f(a.X * s, a.Y * s);
        public static Vec2f operator /(Vec2f a, float s) => new Vec2f(a.X / s, a.Y / s);
        public static bool operator ==(Vec2f a, Vec2f b) => a.Equals(b);
        public static bool operator !=(Vec2f a, Vec2f b) => !a.Equals(b);

        public bool Equals(Vec2f other)
        {
            return MathF.Abs(X - other.X) <= 1e-5f && MathF.Abs(Y - other.Y) <= 1e-5f;
        }

        public override bool Equals(object? obj) => obj is Vec2f other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y);

        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }
}

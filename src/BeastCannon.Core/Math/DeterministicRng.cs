using System;

namespace BeastCannon.Core.Math
{
    /// <summary>
    /// Cross-platform deterministic PRNG (xoshiro128** seeded via splitmix64).
    /// Produces identical sequences across .NET, Unity, and platforms for the same seed.
    /// </summary>
    public sealed class DeterministicRng
    {
        private uint _s0;
        private uint _s1;
        private uint _s2;
        private uint _s3;

        public uint InitialSeed { get; }
        public ulong CallCount { get; private set; }

        public DeterministicRng(uint seed)
        {
            InitialSeed = seed;
            ulong z = seed == 0u ? 0x9E3779B97F4A7C15UL : seed;
            ulong a = SplitMix64(ref z);
            ulong b = SplitMix64(ref z);
            _s0 = (uint)(a & 0xFFFFFFFFUL);
            _s1 = (uint)(a >> 32);
            _s2 = (uint)(b & 0xFFFFFFFFUL);
            _s3 = (uint)(b >> 32);
            if ((_s0 | _s1 | _s2 | _s3) == 0u)
            {
                _s0 = 0x13579BDFu;
                _s1 = 0x2468ACE0u;
                _s2 = 0xFDB97531u;
                _s3 = 0x0ECA8642u;
            }
        }

        public DeterministicRng(int seed) : this(unchecked((uint)seed))
        {
        }

        private static ulong SplitMix64(ref ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            ulong z = x;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private static uint RotL(uint x, int k) => (x << k) | (x >> (32 - k));

        public uint NextUInt()
        {
            CallCount++;
            uint result = RotL(_s1 * 5u, 7) * 9u;
            uint t = _s1 << 9;

            _s2 ^= _s0;
            _s3 ^= _s1;
            _s1 ^= _s2;
            _s0 ^= _s3;

            _s2 ^= t;
            _s3 = RotL(_s3, 11);

            return result;
        }

        /// <summary>Returns a float in [0, 1).</summary>
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        /// <summary>Returns a float in [min, max).</summary>
        public float Range(float min, float max)
        {
            if (max <= min) return min;
            return min + (max - min) * NextFloat();
        }

        /// <summary>Returns an int in [minInclusive, maxExclusive).</summary>
        public int RangeInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }

        /// <summary>Returns true with probability p in [0, 1].</summary>
        public bool Chance(float probability)
        {
            if (probability <= 0f) return false;
            if (probability >= 1f) return true;
            return NextFloat() < probability;
        }

        public ulong ComputeStateHash()
        {
            ulong h = 14695981039346656037UL;
            h = (h ^ _s0) * 1099511628211UL;
            h = (h ^ _s1) * 1099511628211UL;
            h = (h ^ _s2) * 1099511628211UL;
            h = (h ^ _s3) * 1099511628211UL;
            h = (h ^ CallCount) * 1099511628211UL;
            return h;
        }

        public DeterministicRngSnapshot CaptureSnapshot()
        {
            return new DeterministicRngSnapshot(_s0, _s1, _s2, _s3, InitialSeed, CallCount);
        }

        public void RestoreSnapshot(DeterministicRngSnapshot snapshot)
        {
            _s0 = snapshot.S0;
            _s1 = snapshot.S1;
            _s2 = snapshot.S2;
            _s3 = snapshot.S3;
            CallCount = snapshot.CallCount;
        }
    }

    public readonly struct DeterministicRngSnapshot
    {
        public uint S0 { get; }
        public uint S1 { get; }
        public uint S2 { get; }
        public uint S3 { get; }
        public uint InitialSeed { get; }
        public ulong CallCount { get; }

        public DeterministicRngSnapshot(uint s0, uint s1, uint s2, uint s3, uint initialSeed, ulong callCount)
        {
            S0 = s0;
            S1 = s1;
            S2 = s2;
            S3 = s3;
            InitialSeed = initialSeed;
            CallCount = callCount;
        }
    }
}

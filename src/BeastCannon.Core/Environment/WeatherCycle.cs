using System;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Environment
{
    public enum WeatherType
    {
        Clear = 0,
        RainShower = 1,
        Gust = 2,
        HighTide = 3,
        LowTide = 4
    }

    /// <summary>
    /// Forecasted environmental weather cycle with next-turn preview.
    /// Avoids unfair hidden randomness.
    /// </summary>
    public sealed class WeatherCycle
    {
        private static readonly WeatherType[] RotationPool =
        {
            WeatherType.Clear,
            WeatherType.RainShower,
            WeatherType.Gust,
            WeatherType.HighTide,
            WeatherType.LowTide
        };

        public WeatherType Current { get; private set; } = WeatherType.Clear;
        public WeatherType NextPreview { get; private set; } = WeatherType.RainShower;
        public int RemainingTurns { get; private set; } = 2;

        public float WindMultiplier => Current == WeatherType.Gust ? 2.0f : 1.0f;
        public float ElectricDamageMultiplier => Current == WeatherType.RainShower ? 1.15f : 1.0f;
        public bool ExtinguishesFires => Current == WeatherType.RainShower;

        public void Initialize(WeatherType start, WeatherType next, int durationTurns = 2)
        {
            Current = start;
            NextPreview = next;
            RemainingTurns = System.Math.Max(1, durationTurns);
        }

        public float GetTideOffsetY(float tideAmplitude)
        {
            switch (Current)
            {
                case WeatherType.HighTide: return -tideAmplitude;
                case WeatherType.LowTide: return tideAmplitude;
                case WeatherType.RainShower: return -tideAmplitude * 0.35f;
                default: return 0f;
            }
        }

        public WeatherChangedEvent? AdvanceTurn(WorldContext ctx)
        {
            RemainingTurns--;
            if (RemainingTurns > 0)
            {
                return null;
            }

            WeatherType previous = Current;
            Current = NextPreview;
            RemainingTurns = Current == WeatherType.Gust ? ctx.Rng.RangeInt(1, 3) : ctx.Rng.RangeInt(2, 4);

            // Pick a different upcoming preview
            WeatherType next;
            int guard = 0;
            do
            {
                next = RotationPool[ctx.Rng.RangeInt(0, RotationPool.Length)];
                guard++;
            } while (next == Current && guard < 8);
            NextPreview = next;

            var ev = new WeatherChangedEvent(previous, Current, NextPreview, RemainingTurns);
            ctx.Publish(ev);
            return ev;
        }
    }
}

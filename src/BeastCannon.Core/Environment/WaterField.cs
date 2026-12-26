using System;
using System.Collections.Generic;
using BeastCannon.Core.Math;
using BeastCannon.Core.Terrain;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Environment
{
    public sealed class WaterBody
    {
        public float MinX { get; set; }
        public float MaxX { get; set; }
        public float BaseSurfaceY { get; set; }
        public float CurrentSurfaceY { get; set; }
        public float RainExpansionPx { get; set; }

        public WaterBody() { }

        public WaterBody(float minX, float maxX, float baseSurfaceY)
        {
            MinX = minX;
            MaxX = maxX;
            BaseSurfaceY = baseSurfaceY;
            CurrentSurfaceY = baseSurfaceY;
        }

        public bool ContainsX(float x) => x >= MinX && x <= MaxX;
    }

    /// <summary>
    /// Lightweight 1D height-field water system with wave simulation, tide levels,
    /// rain expansion, electric conduction, splash waves, and terrain carving drainage.
    /// </summary>
    public sealed class WaterField
    {
        public int WorldWidth { get; }
        public float BaseSeaLevelY { get; set; }
        public float TideAmplitude { get; set; }
        public float CurrentTideOffsetY { get; private set; }
        public float ColumnSpacing { get; } = 8f;

        private readonly float[] _waveOffsets;
        private readonly float[] _waveVelocities;
        private readonly List<WaterBody> _bodies = new List<WaterBody>();

        public IReadOnlyList<WaterBody> Bodies => _bodies;

        public WaterField(int worldWidth, float baseSeaLevelY, float tideAmplitude = 36f)
        {
            WorldWidth = System.Math.Max(64, worldWidth);
            BaseSeaLevelY = baseSeaLevelY;
            TideAmplitude = tideAmplitude;

            int cols = (int)MathF.Ceiling(WorldWidth / ColumnSpacing) + 1;
            _waveOffsets = new float[cols];
            _waveVelocities = new float[cols];
        }

        public void AddWaterBody(float minX, float maxX, float surfaceY)
        {
            _bodies.Add(new WaterBody(minX, maxX, surfaceY));
        }

        public void SetWeatherState(WeatherType weather, float tideAmplitude)
        {
            TideAmplitude = tideAmplitude;
            switch (weather)
            {
                case WeatherType.HighTide:
                    CurrentTideOffsetY = -tideAmplitude;
                    break;
                case WeatherType.LowTide:
                    CurrentTideOffsetY = tideAmplitude;
                    break;
                case WeatherType.RainShower:
                    CurrentTideOffsetY = -tideAmplitude * 0.35f;
                    break;
                default:
                    CurrentTideOffsetY = 0f;
                    break;
            }

            for (int i = 0; i < _bodies.Count; i++)
            {
                var body = _bodies[i];
                if (weather == WeatherType.RainShower)
                {
                    body.RainExpansionPx = MathF.Min(28f, body.RainExpansionPx + 10f);
                }
                body.CurrentSurfaceY = body.BaseSurfaceY + CurrentTideOffsetY - body.RainExpansionPx * 0.5f;
            }
        }

        public void ExpandOrAddPuddle(float centerX, float halfWidth, float surfaceY)
        {
            float minX = System.Math.Clamp(centerX - halfWidth, 0f, WorldWidth);
            float maxX = System.Math.Clamp(centerX + halfWidth, 0f, WorldWidth);

            for (int i = 0; i < _bodies.Count; i++)
            {
                var b = _bodies[i];
                if (maxX >= b.MinX - 24f && minX <= b.MaxX + 24f)
                {
                    b.MinX = System.Math.Min(b.MinX, minX);
                    b.MaxX = System.Math.Max(b.MaxX, maxX);
                    b.RainExpansionPx = MathF.Min(36f, b.RainExpansionPx + 8f);
                    b.CurrentSurfaceY = b.BaseSurfaceY + CurrentTideOffsetY - b.RainExpansionPx * 0.5f;
                    return;
                }
            }

            AddWaterBody(minX, maxX, surfaceY);
        }

        public bool TryGetSurfaceY(float x, out float surfaceY)
        {
            float bestY = float.MaxValue;
            bool found = false;

            for (int i = 0; i < _bodies.Count; i++)
            {
                var b = _bodies[i];
                float effMin = b.MinX - b.RainExpansionPx;
                float effMax = b.MaxX + b.RainExpansionPx;
                if (x >= effMin && x <= effMax)
                {
                    float y = b.CurrentSurfaceY + SampleWaveOffset(x);
                    if (y < bestY)
                    {
                        bestY = y;
                        found = true;
                    }
                }
            }

            if (!found)
            {
                float globalSea = BaseSeaLevelY + CurrentTideOffsetY + SampleWaveOffset(x);
                surfaceY = globalSea;
                return false;
            }

            surfaceY = bestY;
            return true;
        }

        public bool IsSubmerged(Vec2f pos, ChunkedTerrain? terrain = null)
        {
            if (terrain != null && terrain.IsSolid(pos.X, pos.Y))
            {
                return false;
            }

            if (TryGetSurfaceY(pos.X, out float surfY))
            {
                return pos.Y > surfY;
            }

            float globalSea = BaseSeaLevelY + CurrentTideOffsetY + SampleWaveOffset(pos.X);
            return pos.Y > globalSea;
        }

        public float GetEffectiveSurfaceY(float x)
        {
            if (TryGetSurfaceY(x, out float bodyY))
            {
                return bodyY;
            }
            return BaseSeaLevelY + CurrentTideOffsetY + SampleWaveOffset(x);
        }

        public bool TryGetConnectedBodyBounds(float x, out float minX, out float maxX, out float surfaceY)
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                var b = _bodies[i];
                float effMin = b.MinX - b.RainExpansionPx;
                float effMax = b.MaxX + b.RainExpansionPx;
                if (x >= effMin && x <= effMax)
                {
                    minX = effMin;
                    maxX = effMax;
                    surfaceY = b.CurrentSurfaceY;
                    return true;
                }
            }

            minX = 0f;
            maxX = 0f;
            surfaceY = BaseSeaLevelY + CurrentTideOffsetY;
            return false;
        }

        public void AddSplash(float x, float strength, WorldContext? ctx = null, string sourceId = "")
        {
            int idx = System.Math.Clamp((int)MathF.Round(x / ColumnSpacing), 0, _waveVelocities.Length - 1);
            float clamped = System.Math.Clamp(strength, -180f, 180f);
            _waveVelocities[idx] += clamped;
            if (idx > 0) _waveVelocities[idx - 1] += clamped * 0.5f;
            if (idx + 1 < _waveVelocities.Length) _waveVelocities[idx + 1] += clamped * 0.5f;

            if (ctx != null)
            {
                ctx.Publish(new WaterSplashEvent(x, GetEffectiveSurfaceY(x), MathF.Abs(clamped), sourceId));
            }
        }

        public void OnTerrainCarved(ExplosionEvent explosion, ChunkedTerrain terrain)
        {
            // When terrain is blasted below sea level, expand water into the newly carved channel.
            float seaY = BaseSeaLevelY + CurrentTideOffsetY;
            if (explosion.Y + explosion.Radius >= seaY - 12f)
            {
                ExpandOrAddPuddle(explosion.X, explosion.Radius * 1.15f, seaY);
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            float clampedDt = MathF.Min(dt, 0.05f);
            const float stiffness = 120f;
            const float damping = 4.2f;
            const float spread = 160f;

            int n = _waveOffsets.Length;
            for (int i = 0; i < n; i++)
            {
                float acc = -stiffness * _waveOffsets[i] - damping * _waveVelocities[i];
                _waveVelocities[i] += acc * clampedDt;
                _waveOffsets[i] += _waveVelocities[i] * clampedDt;
            }

            // Simple neighbor coupling
            for (int i = 0; i < n; i++)
            {
                float delta = 0f;
                if (i > 0) delta += _waveOffsets[i - 1] - _waveOffsets[i];
                if (i + 1 < n) delta += _waveOffsets[i + 1] - _waveOffsets[i];
                _waveVelocities[i] += delta * spread * clampedDt;
            }
        }

        public float SampleWaveOffset(float x)
        {
            float fx = System.Math.Clamp(x / ColumnSpacing, 0f, _waveOffsets.Length - 1);
            int i0 = (int)MathF.Floor(fx);
            int i1 = System.Math.Min(_waveOffsets.Length - 1, i0 + 1);
            float t = fx - i0;
            return _waveOffsets[i0] + (_waveOffsets[i1] - _waveOffsets[i0]) * t;
        }
    }
}

using System;
using System.Collections.Generic;
using BeastCannon.Core.Math;
using BeastCannon.Core.World;

namespace BeastCannon.Core.Terrain
{
    public sealed class TerrainChunk
    {
        public const int ChunkSize = 256;

        public int ChunkX { get; }
        public int ChunkY { get; }
        public byte[] Mask { get; }
        public bool IsDirty { get; set; }
        public int DirtyMinX { get; private set; }
        public int DirtyMinY { get; private set; }
        public int DirtyMaxX { get; private set; }
        public int DirtyMaxY { get; private set; }

        public TerrainChunk(int chunkX, int chunkY)
        {
            ChunkX = chunkX;
            ChunkY = chunkY;
            Mask = new byte[ChunkSize * ChunkSize];
            ResetDirty();
        }

        public byte GetLocal(int lx, int ly) => Mask[ly * ChunkSize + lx];

        public void SetLocal(int lx, int ly, byte value)
        {
            int idx = ly * ChunkSize + lx;
            if (Mask[idx] == value) return;
            Mask[idx] = value;
            if (!IsDirty)
            {
                IsDirty = true;
                DirtyMinX = lx;
                DirtyMaxX = lx;
                DirtyMinY = ly;
                DirtyMaxY = ly;
            }
            else
            {
                if (lx < DirtyMinX) DirtyMinX = lx;
                if (lx > DirtyMaxX) DirtyMaxX = lx;
                if (ly < DirtyMinY) DirtyMinY = ly;
                if (ly > DirtyMaxY) DirtyMaxY = ly;
            }
        }

        public void ResetDirty()
        {
            IsDirty = false;
            DirtyMinX = ChunkSize;
            DirtyMinY = ChunkSize;
            DirtyMaxX = -1;
            DirtyMaxY = -1;
        }
    }

    /// <summary>
    /// Chunked 256x256 destructible 2D terrain with deterministic procedural generation,
    /// material masks, tunnel carving, slope/support sampling, and replayable explosion log.
    /// </summary>
    public sealed class ChunkedTerrain
    {
        public const int ChunkSize = TerrainChunk.ChunkSize;

        public int Width { get; }
        public int Height { get; }
        public int ChunksX { get; }
        public int ChunksY { get; }
        public int Seed { get; }
        public string MapId { get; }
        public float AbyssY { get; set; }

        private readonly TerrainChunk[] _chunks;
        private readonly List<ExplosionEvent> _explosionLog = new List<ExplosionEvent>();
        private readonly List<TunnelCarvedEvent> _tunnelLog = new List<TunnelCarvedEvent>();

        public IReadOnlyList<ExplosionEvent> ExplosionLog => _explosionLog;
        public IReadOnlyList<TunnelCarvedEvent> TunnelLog => _tunnelLog;

        public ChunkedTerrain(int width, int height, int seed, string mapId = "emerald_cliff")
        {
            Width = System.Math.Max(ChunkSize, width);
            Height = System.Math.Max(ChunkSize, height);
            Seed = seed;
            MapId = mapId;
            AbyssY = Height - 8f;

            ChunksX = (Width + ChunkSize - 1) / ChunkSize;
            ChunksY = (Height + ChunkSize - 1) / ChunkSize;
            _chunks = new TerrainChunk[ChunksX * ChunksY];

            for (int cy = 0; cy < ChunksY; cy++)
            {
                for (int cx = 0; cx < ChunksX; cx++)
                {
                    _chunks[cy * ChunksX + cx] = new TerrainChunk(cx, cy);
                }
            }
        }

        public static ChunkedTerrain GenerateProcedural(TerrainMapConfig config)
        {
            var terrain = new ChunkedTerrain(config.Width, config.Height, config.Seed, config.MapId)
            {
                AbyssY = config.AbyssY
            };

            var rng = new DeterministicRng(config.Seed);
            float phaseA = rng.Range(0f, MathF.PI * 2f);
            float phaseB = rng.Range(0f, MathF.PI * 2f);
            float waterLevel = config.BaseWaterLevelY;

            for (int x = 0; x < terrain.Width; x++)
            {
                float nx = (float)x / terrain.Width;
                float surfaceY = ComputeSurfaceY(config.MapId, nx, terrain.Height, waterLevel, phaseA, phaseB);
                int topY = System.Math.Clamp((int)MathF.Round(surfaceY), 80, terrain.Height - 24);

                for (int y = topY; y < terrain.Height; y++)
                {
                    int depth = y - topY;
                    TerrainMaterial mat;
                    if (y >= terrain.Height - 16)
                    {
                        mat = TerrainMaterial.Bedrock;
                    }
                    else if (depth < 14)
                    {
                        mat = (config.MapId == "mangrove_isles" && y > waterLevel - 18f)
                            ? TerrainMaterial.Mud
                            : TerrainMaterial.Moss;
                    }
                    else if (depth < 92)
                    {
                        mat = config.MapId == "volcanic_springs" && depth > 48
                            ? TerrainMaterial.Rock
                            : TerrainMaterial.Soil;
                    }
                    else
                    {
                        mat = TerrainMaterial.Rock;
                    }
                    terrain.SetMaterial(x, y, mat);
                }
            }

            // Carve subtle underground cavern pockets for volcanic_springs
            if (config.MapId == "volcanic_springs")
            {
                terrain.CarveEllipseRaw(terrain.Width * 0.28f, terrain.Height * 0.72f, 52f, 22f, false);
                terrain.CarveEllipseRaw(terrain.Width * 0.72f, terrain.Height * 0.70f, 56f, 24f, false);
            }

            terrain.ClearAllDirtyFlags();
            return terrain;
        }

        private static float ComputeSurfaceY(string mapId, float nx, int height, float waterLevel, float phaseA, float phaseB)
        {
            float baseH = height * 0.56f;
            float wave = MathF.Sin(nx * MathF.PI * 2f + phaseA) * 32f + MathF.Sin(nx * MathF.PI * 5f + phaseB) * 14f;

            switch (mapId)
            {
                case "emerald_cliff":
                    // High outer cliffs + central sea basin + gentle hill
                    float centerBasin = MathF.Exp(-MathF.Pow((nx - 0.5f) / 0.19f, 2f)) * (waterLevel - baseH + 145f);
                    float leftCliff = MathF.Exp(-MathF.Pow((nx - 0.16f) / 0.13f, 2f)) * -155f;
                    float rightCliff = MathF.Exp(-MathF.Pow((nx - 0.84f) / 0.14f, 2f)) * -135f;
                    return baseH + centerBasin + leftCliff + rightCliff + wave * 0.55f;

                case "mangrove_isles":
                    // Multiple islands separated by water channels
                    float channels = (MathF.Sin(nx * MathF.PI * 6f) * 0.5f + 0.5f) * 125f;
                    return (waterLevel - 75f) + channels + wave * 0.45f;

                case "highland_falls":
                    // Elevated left plateau basin + steep waterfall drop + lower river
                    float plateau = nx < 0.42f ? -170f : (nx < 0.52f ? -170f + (nx - 0.42f) / 0.10f * 230f : 60f);
                    float upperPool = MathF.Exp(-MathF.Pow((nx - 0.27f) / 0.09f, 2f)) * 90f;
                    float lowerRiver = MathF.Exp(-MathF.Pow((nx - 0.67f) / 0.16f, 2f)) * 75f;
                    return baseH + plateau + upperPool + lowerRiver + wave * 0.35f;

                case "volcanic_springs":
                    // Craggy ridges + twin hot-spring basins
                    float ridge = MathF.Exp(-MathF.Pow((nx - 0.5f) / 0.16f, 2f)) * -120f;
                    float springL = MathF.Exp(-MathF.Pow((nx - 0.28f) / 0.09f, 2f)) * 125f;
                    float springR = MathF.Exp(-MathF.Pow((nx - 0.72f) / 0.09f, 2f)) * 125f;
                    return baseH + ridge + springL + springR + wave * 0.65f;

                default:
                    float basin = MathF.Exp(-MathF.Pow((nx - 0.5f) / 0.2f, 2f)) * 120f;
                    return baseH + basin + wave * 0.5f;
            }
        }

        public TerrainChunk GetChunk(int cx, int cy) => _chunks[cy * ChunksX + cx];

        public IReadOnlyList<TerrainChunk> AllChunks => _chunks;

        public void ClearAllDirtyFlags()
        {
            for (int i = 0; i < _chunks.Length; i++)
            {
                _chunks[i].ResetDirty();
            }
        }

        public TerrainMaterial GetMaterial(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return TerrainMaterial.Empty;
            }
            int cx = x / ChunkSize;
            int cy = y / ChunkSize;
            return (TerrainMaterial)_chunks[cy * ChunksX + cx].GetLocal(x - cx * ChunkSize, y - cy * ChunkSize);
        }

        public void SetMaterial(int x, int y, TerrainMaterial mat)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return;
            }
            int cx = x / ChunkSize;
            int cy = y / ChunkSize;
            _chunks[cy * ChunksX + cx].SetLocal(x - cx * ChunkSize, y - cy * ChunkSize, (byte)mat);
        }

        public bool IsSolid(int x, int y) => GetMaterial(x, y) != TerrainMaterial.Empty;

        public bool IsSolid(float x, float y) => IsSolid((int)MathF.Floor(x), (int)MathF.Floor(y));

        public void FillRect(int x0, int y0, int x1, int y1, TerrainMaterial mat)
        {
            int sx = System.Math.Max(0, System.Math.Min(x0, x1));
            int ex = System.Math.Min(Width - 1, System.Math.Max(x0, x1));
            int sy = System.Math.Max(0, System.Math.Min(y0, y1));
            int ey = System.Math.Min(Height - 1, System.Math.Max(y0, y1));
            for (int y = sy; y <= ey; y++)
            {
                for (int x = sx; x <= ex; x++)
                {
                    SetMaterial(x, y, mat);
                }
            }
        }

        public void ApplyExplosion(ExplosionEvent explosion, bool recordLog = true)
        {
            if (recordLog)
            {
                explosion.SequenceIndex = _explosionLog.Count;
                _explosionLog.Add(explosion);
            }

            float rx = explosion.Radius;
            float ry = explosion.Radius;
            switch (explosion.Shape)
            {
                case BlastShape.EllipseWide:
                    rx *= 1.35f;
                    ry *= 0.75f;
                    break;
                case BlastShape.EllipseTall:
                    rx *= 0.75f;
                    ry *= 1.35f;
                    break;
                case BlastShape.Directional:
                    rx *= 1.2f;
                    ry *= 0.9f;
                    break;
            }

            CarveEllipseRaw(explosion.X, explosion.Y, rx, ry, preserveBedrock: true);
        }

        /// <summary>Carves a tunnel (used by burrowing actors) destroying Soil, Mud, Moss (and optionally Rock), preserving Bedrock.</summary>
        public int CarveTunnel(float x, float y, float radius, bool canCarveRock = false, bool recordLog = true, string sourceId = "")
        {
            if (recordLog)
            {
                _tunnelLog.Add(new TunnelCarvedEvent(x, y, radius, sourceId));
            }

            int carved = 0;
            float r2 = radius * radius;
            int minX = System.Math.Max(0, (int)MathF.Floor(x - radius));
            int maxX = System.Math.Min(Width - 1, (int)MathF.Ceiling(x + radius));
            int minY = System.Math.Max(0, (int)MathF.Floor(y - radius));
            int maxY = System.Math.Min(Height - 1, (int)MathF.Ceiling(y + radius));

            for (int py = minY; py <= maxY; py++)
            {
                float dy = py - y;
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = px - x;
                    if (dx * dx + dy * dy > r2) continue;
                    TerrainMaterial mat = GetMaterial(px, py);
                    if (mat == TerrainMaterial.Empty || mat == TerrainMaterial.Bedrock) continue;
                    if (mat == TerrainMaterial.Rock && !canCarveRock) continue;
                    SetMaterial(px, py, TerrainMaterial.Empty);
                    carved++;
                }
            }
            return carved;
        }

        private void CarveEllipseRaw(float cx, float cy, float rx, float ry, bool preserveBedrock)
        {
            if (rx <= 0.1f || ry <= 0.1f) return;
            float invRx2 = 1f / (rx * rx);
            float invRy2 = 1f / (ry * ry);

            int minX = System.Math.Max(0, (int)MathF.Floor(cx - rx));
            int maxX = System.Math.Min(Width - 1, (int)MathF.Ceiling(cx + rx));
            int minY = System.Math.Max(0, (int)MathF.Floor(cy - ry));
            int maxY = System.Math.Min(Height - 1, (int)MathF.Ceiling(cy + ry));

            for (int py = minY; py <= maxY; py++)
            {
                float dy = py - cy;
                float ny2 = dy * dy * invRy2;
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = px - cx;
                    if (dx * dx * invRx2 + ny2 > 1f) continue;
                    TerrainMaterial mat = GetMaterial(px, py);
                    if (mat == TerrainMaterial.Empty) continue;
                    if (preserveBedrock && mat == TerrainMaterial.Bedrock) continue;
                    SetMaterial(px, py, TerrainMaterial.Empty);
                }
            }
        }

        /// <summary>Finds top-most solid pixel Y at column x starting from startY downward.</summary>
        public bool FindSurfaceY(float x, float startY, float maxSearchDist, out float groundY, out TerrainMaterial mat)
        {
            int ix = System.Math.Clamp((int)MathF.Round(x), 0, Width - 1);
            int sy = System.Math.Clamp((int)MathF.Floor(startY), 0, Height - 1);
            int ey = System.Math.Min(Height - 1, (int)MathF.Ceiling(startY + maxSearchDist));

            for (int y = sy; y <= ey; y++)
            {
                TerrainMaterial m = GetMaterial(ix, y);
                if (m != TerrainMaterial.Empty)
                {
                    groundY = y;
                    mat = m;
                    return true;
                }
            }

            groundY = AbyssY;
            mat = TerrainMaterial.Empty;
            return false;
        }

        /// <summary>
        /// Samples ground support under an entity at (pos.X, pos.Y) with footprint radius.
        /// Returns grounded flag, surface Y, surface normal, slope angle (0..90 deg), and material.
        /// </summary>
        public SupportSample SampleSupport(Vec2f pos, float radius)
        {
            float probeSpan = MathF.Max(4f, radius * 0.65f);
            float searchStart = MathF.Max(0f, pos.Y - radius - 14f);
            float maxSearch = radius * 2.4f + 24f;

            bool hitC = FindSurfaceY(pos.X, searchStart, maxSearch, out float yC, out TerrainMaterial matC);
            bool hitL = FindSurfaceY(pos.X - probeSpan, searchStart, maxSearch, out float yL, out _);
            bool hitR = FindSurfaceY(pos.X + probeSpan, searchStart, maxSearch, out float yR, out _);

            if (!hitC && !hitL && !hitR)
            {
                return new SupportSample(false, AbyssY, Vec2f.Up, 0f, TerrainMaterial.Empty, pos.Y >= AbyssY - 4f);
            }

            float supportY = hitC ? yC : (hitL && hitR ? System.Math.Min(yL, yR) : (hitL ? yL : yR));
            float feetY = pos.Y + radius;
            bool isGrounded = feetY >= supportY - 6f && feetY <= supportY + 18f;

            float leftY = hitL ? yL : supportY;
            float rightY = hitR ? yR : supportY;
            float dx = probeSpan * 2f;
            float dy = rightY - leftY;
            // Tangent along slope is (dx, dy); upward normal in Y-down coords is (dy, -dx)
            Vec2f normal = new Vec2f(dy, -dx).Normalized();
            if (normal.Y > 0f) normal = -normal;
            float slopeDeg = MathF.Abs(MathF.Atan2(MathF.Abs(dy), dx) * (180f / MathF.PI));

            TerrainMaterial mat = hitC ? matC : GetMaterial((int)MathF.Round(pos.X), (int)MathF.Round(supportY));
            return new SupportSample(isGrounded, supportY, normal, slopeDeg, mat, supportY >= AbyssY - 2f);
        }

        public bool CheckCircleSolid(Vec2f center, float radius)
        {
            int minX = System.Math.Max(0, (int)MathF.Floor(center.X - radius));
            int maxX = System.Math.Min(Width - 1, (int)MathF.Ceiling(center.X + radius));
            int minY = System.Math.Max(0, (int)MathF.Floor(center.Y - radius));
            int maxY = System.Math.Min(Height - 1, (int)MathF.Ceiling(center.Y + radius));
            float r2 = radius * radius;

            for (int y = minY; y <= maxY; y += 2)
            {
                float dy = y - center.Y;
                for (int x = minX; x <= maxX; x += 2)
                {
                    float dx = x - center.X;
                    if (dx * dx + dy * dy > r2) continue;
                    if (IsSolid(x, y)) return true;
                }
            }
            return false;
        }

        public void ReplayLog(IEnumerable<ExplosionEvent> explosions, IEnumerable<TunnelCarvedEvent>? tunnels = null)
        {
            foreach (var ex in explosions)
            {
                ApplyExplosion(ex, recordLog: true);
            }
            if (tunnels != null)
            {
                foreach (var t in tunnels)
                {
                    CarveTunnel(t.X, t.Y, t.Radius, canCarveRock: false, recordLog: true, sourceId: t.SourceId);
                }
            }
        }

        /// <summary>Computes a deterministic 64-bit FNV-1a hash over all chunk byte masks.</summary>
        public ulong ComputeStateHash()
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < _chunks.Length; i++)
            {
                byte[] mask = _chunks[i].Mask;
                for (int j = 0; j < mask.Length; j++)
                {
                    hash ^= mask[j];
                    hash *= 1099511628211UL;
                }
            }
            return hash;
        }

        public string ComputeStateHashHex() => ComputeStateHash().ToString("x16");

        /// <summary>Returns surface friction / fuel penalty factor by terrain material.</summary>
        public static float GetFuelMultiplierForMaterial(TerrainMaterial mat)
        {
            switch (mat)
            {
                case TerrainMaterial.Mud: return 1.45f;
                case TerrainMaterial.Moss: return 0.95f;
                case TerrainMaterial.Rock: return 1.05f;
                default: return 1.0f;
            }
        }

        public static float GetRollingFrictionForMaterial(TerrainMaterial mat)
        {
            switch (mat)
            {
                case TerrainMaterial.Mud: return 0.72f;
                case TerrainMaterial.Moss: return 0.97f;
                case TerrainMaterial.Rock: return 0.94f;
                default: return 0.91f;
            }
        }
    }
}

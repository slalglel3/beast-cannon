using System;
using System.Collections.Generic;
using UnityEngine;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Renders destructible 256x256 terrain chunks mirroring BeastCannon.Core ChunkedTerrain.
    /// Applies dirty-rect Texture2D updates per explosion without rebuilding Box2D colliders.
    /// </summary>
    public sealed class TerrainChunkRenderer : MonoBehaviour
    {
        public const int ChunkSize = 256;

        [Header("World Scale")]
        [SerializeField] private float pixelsPerUnit = 32f;
        [SerializeField] private int worldChunksX = 8;
        [SerializeField] private int worldChunksY = 4;

        private sealed class ChunkVisual
        {
            public int cx;
            public int cy;
            public Texture2D texture;
            public Sprite sprite;
            public SpriteRenderer renderer;
            public Color32[] pixels;
            public byte[] materials;
            public bool isDirty;
            public int dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY;
        }

        private readonly Dictionary<long, ChunkVisual> _chunks = new Dictionary<long, ChunkVisual>();

        // Bright eco-mecha cliff palette
        private static readonly Color32 ColEmpty = new Color32(0, 0, 0, 0);
        private static readonly Color32 ColSoilA = new Color32(150, 99, 59, 255);
        private static readonly Color32 ColSoilB = new Color32(128, 82, 48, 255);
        private static readonly Color32 ColRockA = new Color32(114, 126, 138, 255);
        private static readonly Color32 ColRockB = new Color32(88, 98, 110, 255);
        private static readonly Color32 ColMud = new Color32(94, 70, 52, 255);
        private static readonly Color32 ColMossCap = new Color32(78, 168, 72, 255);
        private static readonly Color32 ColMossLip = new Color32(112, 206, 92, 255);
        private static readonly Color32 ColBedrock = new Color32(52, 58, 66, 255);
        private static readonly Color32 ColScorch = new Color32(58, 44, 38, 255);

        public void Initialize(int chunksX, int chunksY)
        {
            ClearChunks();
            worldChunksX = chunksX;
            worldChunksY = chunksY;
            for (int cy = 0; cy < chunksY; cy++)
            {
                for (int cx = 0; cx < chunksX; cx++)
                {
                    CreateChunk(cx, cy);
                }
            }
        }

        /// <summary>
        /// Uploads a full chunk material byte[256*256] matching BeastCannon.Core ChunkedTerrain.
        /// </summary>
        public void SetChunkMaterials(int cx, int cy, byte[] materialMask)
        {
            if (materialMask == null || materialMask.Length < ChunkSize * ChunkSize) return;
            ChunkVisual chunk = GetOrCreateChunk(cx, cy);
            Buffer.BlockCopy(materialMask, 0, chunk.materials, 0, ChunkSize * ChunkSize);
            RebuildPixels(chunk, 0, 0, ChunkSize - 1, ChunkSize - 1, false);
            MarkDirty(chunk, 0, 0, ChunkSize - 1, ChunkSize - 1);
        }

        /// <summary>
        /// Applies a circular or elliptical explosion crater with scorched rim across all touched chunks.
        /// </summary>
        public void ApplyExplosion(ExplosionLogDto ev)
        {
            if (ev == null || ev.radius <= 0f) return;
            float scorchR = ev.radius + 5f;
            int minX = Mathf.FloorToInt(ev.x - scorchR);
            int maxX = Mathf.CeilToInt(ev.x + scorchR);
            int minY = Mathf.FloorToInt(ev.y - scorchR);
            int maxY = Mathf.CeilToInt(ev.y + scorchR);

            int minCx = Mathf.Max(0, minX / ChunkSize);
            int maxCx = Mathf.Min(worldChunksX - 1, maxX / ChunkSize);
            int minCy = Mathf.Max(0, minY / ChunkSize);
            int maxCy = Mathf.Min(worldChunksY - 1, maxY / ChunkSize);

            float r2 = ev.radius * ev.radius;
            float sr2 = scorchR * scorchR;

            for (int cy = minCy; cy <= maxCy; cy++)
            {
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    if (!_chunks.TryGetValue(PackKey(cx, cy), out var chunk)) continue;
                    int baseX = cx * ChunkSize;
                    int baseY = cy * ChunkSize;
                    int lx0 = Mathf.Clamp(minX - baseX, 0, ChunkSize - 1);
                    int lx1 = Mathf.Clamp(maxX - baseX, 0, ChunkSize - 1);
                    int ly0 = Mathf.Clamp(minY - baseY, 0, ChunkSize - 1);
                    int ly1 = Mathf.Clamp(maxY - baseY, 0, ChunkSize - 1);

                    bool changed = false;
                    for (int ly = ly0; ly <= ly1; ly++)
                    {
                        float dy = (baseY + ly) - ev.y;
                        for (int lx = lx0; lx <= lx1; lx++)
                        {
                            float dx = (baseX + lx) - ev.x;
                            float d2 = dx * dx + dy * dy;
                            int idx = ly * ChunkSize + lx;
                            byte mat = chunk.materials[idx];
                            if (mat == (byte)TerrainMaterialByte.Empty || mat == (byte)TerrainMaterialByte.Bedrock)
                                continue;

                            if (d2 <= r2)
                            {
                                chunk.materials[idx] = (byte)TerrainMaterialByte.Empty;
                                chunk.pixels[idx] = ColEmpty;
                                changed = true;
                            }
                            else if (d2 <= sr2)
                            {
                                chunk.pixels[idx] = Color32.Lerp(chunk.pixels[idx], ColScorch, 0.55f);
                                changed = true;
                            }
                        }
                    }

                    if (changed)
                    {
                        MarkDirty(chunk, lx0, ly0, lx1, ly1);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            foreach (var kvp in _chunks)
            {
                var c = kvp.Value;
                if (!c.isDirty) continue;
                // Unity Texture2D.Apply pushes only once per dirty chunk per frame.
                c.texture.SetPixels32(c.pixels);
                c.texture.Apply(false, false);
                c.isDirty = false;
            }
        }

        private void RebuildPixels(ChunkVisual chunk, int x0, int y0, int x1, int y1, bool scorchHint)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int idx = y * ChunkSize + x;
                    var mat = (TerrainMaterialByte)chunk.materials[idx];
                    if (mat == TerrainMaterialByte.Empty)
                    {
                        chunk.pixels[idx] = ColEmpty;
                        continue;
                    }

                    bool isTopEdge = y + 1 < ChunkSize && chunk.materials[(y + 1) * ChunkSize + x] == (byte)TerrainMaterialByte.Empty;
                    bool isSubTop = y + 3 < ChunkSize && chunk.materials[(y + 3) * ChunkSize + x] == (byte)TerrainMaterialByte.Empty;
                    int strata = ((chunk.cx * ChunkSize + x) / 14 + (chunk.cy * ChunkSize + y) / 9) & 1;

                    Color32 col;
                    switch (mat)
                    {
                        case TerrainMaterialByte.Soil:
                            col = isTopEdge ? ColMossLip : (isSubTop ? ColMossCap : (strata == 0 ? ColSoilA : ColSoilB));
                            break;
                        case TerrainMaterialByte.Rock:
                            col = strata == 0 ? ColRockA : ColRockB;
                            break;
                        case TerrainMaterialByte.Mud:
                            col = ColMud;
                            break;
                        case TerrainMaterialByte.Moss:
                            col = isTopEdge ? ColMossLip : ColMossCap;
                            break;
                        case TerrainMaterialByte.Bedrock:
                            col = ColBedrock;
                            break;
                        default:
                            col = ColSoilA;
                            break;
                    }

                    if (scorchHint) col = Color32.Lerp(col, ColScorch, 0.35f);
                    chunk.pixels[idx] = col;
                }
            }
        }

        private ChunkVisual GetOrCreateChunk(int cx, int cy)
        {
            long key = PackKey(cx, cy);
            return _chunks.TryGetValue(key, out var existing) ? existing : CreateChunk(cx, cy);
        }

        private ChunkVisual CreateChunk(int cx, int cy)
        {
            var tex = new Texture2D(ChunkSize, ChunkSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var sprite = Sprite.Create(tex, new Rect(0, 0, ChunkSize, ChunkSize), Vector2.zero, pixelsPerUnit);
            var go = new GameObject($"TerrainChunk_{cx}_{cy}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3((cx * ChunkSize) / pixelsPerUnit, (cy * ChunkSize) / pixelsPerUnit, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;

            var visual = new ChunkVisual
            {
                cx = cx,
                cy = cy,
                texture = tex,
                sprite = sprite,
                renderer = sr,
                pixels = new Color32[ChunkSize * ChunkSize],
                materials = new byte[ChunkSize * ChunkSize],
                dirtyMinX = ChunkSize,
                dirtyMinY = ChunkSize,
                dirtyMaxX = -1,
                dirtyMaxY = -1
            };
            _chunks[PackKey(cx, cy)] = visual;
            return visual;
        }

        private static void MarkDirty(ChunkVisual c, int x0, int y0, int x1, int y1)
        {
            c.isDirty = true;
            c.dirtyMinX = Mathf.Min(c.dirtyMinX, x0);
            c.dirtyMinY = Mathf.Min(c.dirtyMinY, y0);
            c.dirtyMaxX = Mathf.Max(c.dirtyMaxX, x1);
            c.dirtyMaxY = Mathf.Max(c.dirtyMaxY, y1);
        }

        private void ClearChunks()
        {
            foreach (var kvp in _chunks)
            {
                var c = kvp.Value;
                if (c.sprite != null) Destroy(c.sprite);
                if (c.texture != null) Destroy(c.texture);
                if (c.renderer != null) Destroy(c.renderer.gameObject);
            }
            _chunks.Clear();
        }

        private void OnDestroy() => ClearChunks();

        private static long PackKey(int cx, int cy) => ((long)cx << 32) | (uint)cy;
    }
}

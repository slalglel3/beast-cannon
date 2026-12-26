using System;
using UnityEngine;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// 1D spring height-field water surface matching BeastCannon.Core WaterField.
    /// Renders waves, tide transitions, rain ripples, electric conduction arcs, and splash bursts.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WaterSurfaceView : MonoBehaviour
    {
        [Header("Geometry")]
        [SerializeField] private int columns = 96;
        [SerializeField] private float widthUnits = 40f;
        [SerializeField] private float depthUnits = 6f;
        [SerializeField] private float baseSurfaceY = 0f;

        [Header("Spring Physics")]
        [SerializeField] private float stiffness = 48f;
        [SerializeField] private float damping = 3.2f;
        [SerializeField] private float spread = 0.22f;

        [Header("Colors")]
        [SerializeField] private Color topColor = new Color(0.18f, 0.72f, 0.94f, 0.76f);
        [SerializeField] private Color deepColor = new Color(0.06f, 0.29f, 0.56f, 0.90f);
        [SerializeField] private Color electricColor = new Color(0.42f, 0.95f, 1.0f, 0.95f);

        private float[] _heights;
        private float[] _velocities;
        private float[] _leftDeltas;
        private float[] _rightDeltas;
        private float _targetTideOffset;
        private float _currentTideOffset;
        private float _electricFlashTimer;
        private float _rainIntensity;

        private Mesh _mesh;
        private Vector3[] _verts;
        private Color[] _colors;
        private int[] _tris;

        private void Awake()
        {
            AllocateMesh();
        }

        private void AllocateMesh()
        {
            columns = Mathf.Max(8, columns);
            _heights = new float[columns];
            _velocities = new float[columns];
            _leftDeltas = new float[columns];
            _rightDeltas = new float[columns];

            _mesh = new Mesh { name = "WaterSurfaceMesh" };
            _mesh.MarkDynamic();
            _verts = new Vector3[columns * 2];
            _colors = new Color[columns * 2];
            _tris = new int[(columns - 1) * 6];

            int t = 0;
            for (int i = 0; i < columns - 1; i++)
            {
                int topL = i * 2;
                int botL = topL + 1;
                int topR = topL + 2;
                int botR = topL + 3;
                _tris[t++] = topL;
                _tris[t++] = topR;
                _tris[t++] = botL;
                _tris[t++] = botL;
                _tris[t++] = topR;
                _tris[t++] = botR;
            }
            UpdateGeometry();
            _mesh.triangles = _tris;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        public void SetTideOffset(float offsetUnits) => _targetTideOffset = offsetUnits;

        public void SetRainIntensity(float intensity01) => _rainIntensity = Mathf.Clamp01(intensity01);

        public void TriggerElectricConduction(float durationSec = 0.85f)
        {
            _electricFlashTimer = Mathf.Max(_electricFlashTimer, durationSec);
        }

        /// <summary>
        /// Applies a splash impulse (boulder plunge, Shark breach, projectile impact).
        /// </summary>
        public void SplashAtWorldX(float worldX, float impulseVelocity, float spreadCols = 2f)
        {
            float localX = worldX - transform.position.x;
            float norm = Mathf.Clamp01(localX / Mathf.Max(0.01f, widthUnits));
            int center = Mathf.RoundToInt(norm * (columns - 1));
            int r = Mathf.CeilToInt(spreadCols);
            for (int i = center - r; i <= center + r; i++)
            {
                if (i < 0 || i >= columns) continue;
                float falloff = 1f - Mathf.Abs(i - center) / (r + 1f);
                _velocities[i] += impulseVelocity * falloff;
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(0.033f, Time.deltaTime);
            _currentTideOffset = Mathf.Lerp(_currentTideOffset, _targetTideOffset, dt * 1.4f);

            // Subtle ambient swell + rain droplets
            float now = Time.time;
            for (int i = 0; i < columns; i++)
            {
                float ambient = Mathf.Sin(now * 2.1f + i * 0.28f) * 0.045f + Mathf.Cos(now * 1.1f - i * 0.17f) * 0.025f;
                float displacement = _heights[i] - ambient;
                float accel = -stiffness * displacement - damping * _velocities[i];
                _velocities[i] += accel * dt;
                _heights[i] += _velocities[i] * dt;
            }

            if (_rainIntensity > 0.05f && UnityEngine.Random.value < _rainIntensity * dt * 20f)
            {
                int idx = UnityEngine.Random.Range(1, columns - 1);
                _velocities[idx] -= 1.2f * _rainIntensity;
            }

            // Neighbor wave propagation
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < columns; i++)
                {
                    if (i > 0)
                    {
                        _leftDeltas[i] = spread * (_heights[i] - _heights[i - 1]);
                        _velocities[i - 1] += _leftDeltas[i];
                    }
                    if (i < columns - 1)
                    {
                        _rightDeltas[i] = spread * (_heights[i] - _heights[i + 1]);
                        _velocities[i + 1] += _rightDeltas[i];
                    }
                }
                for (int i = 0; i < columns; i++)
                {
                    if (i > 0) _heights[i - 1] += _leftDeltas[i] * dt * 18f;
                    if (i < columns - 1) _heights[i + 1] += _rightDeltas[i] * dt * 18f;
                }
            }

            if (_electricFlashTimer > 0f) _electricFlashTimer = Mathf.Max(0f, _electricFlashTimer - dt);
            UpdateGeometry();
        }

        private void UpdateGeometry()
        {
            float dx = widthUnits / (columns - 1);
            float bottomY = baseSurfaceY - depthUnits;
            bool electrified = _electricFlashTimer > 0f;
            float arcPulse = electrified ? 0.5f + 0.5f * Mathf.Sin(Time.time * 48f) : 0f;

            for (int i = 0; i < columns; i++)
            {
                float x = i * dx;
                float topY = baseSurfaceY + _currentTideOffset + _heights[i];
                _verts[i * 2] = new Vector3(x, topY, 0f);
                _verts[i * 2 + 1] = new Vector3(x, bottomY, 0f);

                Color topC = electrified ? Color.Lerp(topColor, electricColor, 0.45f + 0.45f * arcPulse) : topColor;
                _colors[i * 2] = topC;
                _colors[i * 2 + 1] = deepColor;
            }

            _mesh.vertices = _verts;
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}

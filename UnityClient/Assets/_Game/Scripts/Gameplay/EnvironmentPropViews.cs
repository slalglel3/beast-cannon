using UnityEngine;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Visual view for cliffside RollingBoulder matching BeastCannon.Core.
    /// Rolls proportionally to horizontal displacement, kicks dust on slope impact, and triggers water splash.
    /// </summary>
    public sealed class RollingBoulderView : MonoBehaviour
    {
        [SerializeField] private Transform visualSpin;
        [SerializeField] private float radiusUnits = 0.75f;
        [SerializeField] private ParticleSystem dustVfx;
        [SerializeField] private WaterSurfaceView waterSurface;

        private float _prevX;
        private bool _initialized;

        public void ApplyPosition(Vector2 pos, bool grounded, bool splashedWater)
        {
            if (!_initialized)
            {
                _prevX = pos.x;
                _initialized = true;
            }

            float dx = pos.x - _prevX;
            _prevX = pos.x;
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);

            if (visualSpin != null && Mathf.Abs(dx) > 0.0005f)
            {
                float angleDeg = -(dx / Mathf.Max(0.1f, radiusUnits)) * Mathf.Rad2Deg;
                visualSpin.Rotate(0f, 0f, angleDeg);
            }

            if (grounded && Mathf.Abs(dx) > 0.03f && dustVfx != null)
            {
                dustVfx.Emit(1);
            }

            if (splashedWater && waterSurface != null)
            {
                waterSurface.SplashAtWorldX(pos.x, -4.5f, 4f);
            }
        }
    }

    /// <summary>
    /// Destructible cover tree: gently sways in wind, topples smoothly when undermined, burns/smokes until rain extinguishes.
    /// </summary>
    public sealed class TreeObjectView : MonoBehaviour
    {
        [SerializeField] private Transform canopyPivot;
        [SerializeField] private ParticleSystem fireVfx;
        [SerializeField] private ParticleSystem smokeVfx;

        private float _wind;
        private float _targetToppleDeg;
        private float _currentToppleDeg;

        public void ApplyState(float wind, bool isToppled, float toppleSideSign, bool isBurning)
        {
            _wind = wind;
            _targetToppleDeg = isToppled ? (-84f * Mathf.Sign(toppleSideSign == 0f ? 1f : toppleSideSign)) : 0f;

            if (fireVfx != null && fireVfx.isPlaying != isBurning)
            {
                if (isBurning) fireVfx.Play(); else fireVfx.Stop();
            }
            if (smokeVfx != null && smokeVfx.isPlaying != isBurning)
            {
                if (isBurning) smokeVfx.Play(); else smokeVfx.Stop();
            }
        }

        private void Update()
        {
            _currentToppleDeg = Mathf.MoveTowards(_currentToppleDeg, _targetToppleDeg, Time.deltaTime * 110f);
            if (canopyPivot != null)
            {
                float sway = _targetToppleDeg == 0f ? Mathf.Sin(Time.time * 1.8f + transform.position.x) * (_wind * 0.45f) : 0f;
                canopyPivot.localRotation = Quaternion.Euler(0f, 0f, _currentToppleDeg + sway);
            }
        }
    }

    /// <summary>
    /// Stealth cover bush: rustles when a unit hides inside, burns on fire contact, extinguishes on rain/water.
    /// </summary>
    public sealed class BushObjectView : MonoBehaviour
    {
        [SerializeField] private Transform foliage;
        [SerializeField] private ParticleSystem fireVfx;

        private float _rustleTimer;
        private bool _isDestroyed;

        public void TriggerRustle() => _rustleTimer = 0.45f;

        public void ApplyState(bool isBurning, bool isDestroyed)
        {
            _isDestroyed = isDestroyed;
            if (foliage != null) foliage.gameObject.SetActive(!isDestroyed);
            if (fireVfx != null && fireVfx.isPlaying != (isBurning && !isDestroyed))
            {
                if (isBurning && !isDestroyed) fireVfx.Play(); else fireVfx.Stop();
            }
        }

        private void Update()
        {
            if (_isDestroyed || foliage == null) return;
            if (_rustleTimer > 0f)
            {
                _rustleTimer = Mathf.Max(0f, _rustleTimer - Time.deltaTime);
                float shake = Mathf.Sin(Time.time * 36f) * 0.08f * (_rustleTimer / 0.45f);
                foliage.localScale = new Vector3(1f + shake, 1f - shake * 0.6f, 1f);
            }
            else
            {
                foliage.localScale = Vector3.Lerp(foliage.localScale, Vector3.one, Time.deltaTime * 8f);
            }
        }
    }
}

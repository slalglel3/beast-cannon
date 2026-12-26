using UnityEngine;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Smart combat camera that smoothly tracks active turn robots, flying projectiles,
    /// rolling boulders, Elephant tremors, and dramatic roars while supporting mobile pinch zoom.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SmartCameraController : MonoBehaviour
    {
        [Header("Follow & Zoom")]
        [SerializeField] private float followLerp = 5.5f;
        [SerializeField] private float zoomLerp = 4.0f;
        [SerializeField] private float defaultOrthoSize = 7.2f;
        [SerializeField] private float minOrthoSize = 4.2f;
        [SerializeField] private float maxOrthoSize = 14.5f;
        [SerializeField] private Rect worldBounds = new Rect(-5f, -4f, 52f, 28f);

        private Camera _cam;
        private Transform _target;
        private Vector3 _focusPoint;
        private float _targetOrthoSize;
        private float _shakeAmplitude;
        private float _shakeTimer;
        private bool _overviewMode;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _targetOrthoSize = defaultOrthoSize;
            _focusPoint = transform.position;
        }

        public void FocusTarget(Transform target, float orthoSizeOverride = -1f)
        {
            _target = target;
            _overviewMode = false;
            if (orthoSizeOverride > 0f)
            {
                _targetOrthoSize = Mathf.Clamp(orthoSizeOverride, minOrthoSize, maxOrthoSize);
            }
        }

        public void FocusWorldPoint(Vector2 worldPos, float orthoSizeOverride = -1f)
        {
            _target = null;
            _focusPoint = new Vector3(worldPos.x, worldPos.y, transform.position.z);
            if (orthoSizeOverride > 0f)
            {
                _targetOrthoSize = Mathf.Clamp(orthoSizeOverride, minOrthoSize, maxOrthoSize);
            }
        }

        public void ToggleOverview()
        {
            _overviewMode = !_overviewMode;
            if (_overviewMode)
            {
                _target = null;
                _focusPoint = new Vector3(worldBounds.center.x, worldBounds.center.y, transform.position.z);
                _targetOrthoSize = maxOrthoSize;
            }
            else
            {
                _targetOrthoSize = defaultOrthoSize;
            }
        }

        public void AddShake(float amplitude, float durationSec)
        {
            _shakeAmplitude = Mathf.Max(_shakeAmplitude, amplitude);
            _shakeTimer = Mathf.Max(_shakeTimer, durationSec);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_target != null)
            {
                _focusPoint = new Vector3(_target.position.x, _target.position.y + 0.6f, transform.position.z);
            }

            // Pinch zoom on mobile touch
            if (Input.touchCount == 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);
                float prevDist = (t0.position - t0.deltaPosition - (t1.position - t1.deltaPosition)).magnitude;
                float curDist = (t0.position - t1.position).magnitude;
                float delta = (prevDist - curDist) * 0.015f;
                _targetOrthoSize = Mathf.Clamp(_targetOrthoSize + delta, minOrthoSize, maxOrthoSize);
            }

            Vector3 smoothed = Vector3.Lerp(transform.position, _focusPoint, dt * followLerp);
            smoothed.x = Mathf.Clamp(smoothed.x, worldBounds.xMin, worldBounds.xMax);
            smoothed.y = Mathf.Clamp(smoothed.y, worldBounds.yMin, worldBounds.yMax);

            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                Vector2 jitter = Random.insideUnitCircle * _shakeAmplitude * Mathf.Clamp01(_shakeTimer * 4f);
                smoothed.x += jitter.x;
                smoothed.y += jitter.y;
                if (_shakeTimer <= 0f) _shakeAmplitude = 0f;
            }

            transform.position = smoothed;
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetOrthoSize, dt * zoomLerp);
        }
    }
}

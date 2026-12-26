using UnityEngine;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Visual controller for WolfRobot's independent WolfPup summon.
    /// Trots away from owner each turn, pulses fuse beacon as AgeTurns approaches 5, and pops crater VFX on detonation.
    /// </summary>
    public sealed class WolfPupView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SpriteRenderer beaconGlowRenderer;
        [SerializeField] private ParticleSystem detonationVfx;
        [SerializeField] private float maxTurns = 5f;

        private float _hopPhase;
        private int _ageTurns;
        private bool _isMoving;
        private int _facingSign = 1;

        public void ApplyState(Vector2 worldPos, int ageTurns, bool isMoving, int facingSign)
        {
            transform.position = new Vector3(worldPos.x, worldPos.y, transform.position.z);
            _ageTurns = Mathf.Clamp(ageTurns, 0, Mathf.RoundToInt(maxTurns));
            _isMoving = isMoving;
            _facingSign = facingSign >= 0 ? 1 : -1;
            if (bodyRenderer != null) bodyRenderer.flipX = _facingSign < 0;
        }

        public void PlayDetonate()
        {
            if (detonationVfx != null)
            {
                detonationVfx.transform.SetParent(null, true);
                detonationVfx.Play();
                Destroy(detonationVfx.gameObject, 1.8f);
            }
            Destroy(gameObject);
        }

        private void Update()
        {
            float urgency = _ageTurns / Mathf.Max(1f, maxTurns);
            _hopPhase += Time.deltaTime * (_isMoving ? 14f : 5.5f);

            if (bodyRenderer != null)
            {
                float hop = Mathf.Abs(Mathf.Sin(_hopPhase)) * (_isMoving ? 0.14f : 0.04f);
                bodyRenderer.transform.localPosition = new Vector3(0f, hop, 0f);
                bodyRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(_hopPhase) * (_isMoving ? 8f : 2.5f));
            }

            if (beaconGlowRenderer != null)
            {
                float pulseSpeed = Mathf.Lerp(3f, 18f, urgency);
                float alpha = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed));
                Color c = Color.Lerp(new Color(0.28f, 0.85f, 1f), new Color(1f, 0.52f, 0.12f), urgency);
                c.a = alpha;
                beaconGlowRenderer.color = c;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace BeastCannon.UnityClient.UI
{
    /// <summary>
    /// All-ages BLOODLESS BleedAlert badge for unit overhead HP bars and HUD slots.
    /// Visualizes Shark's mechanical fluid-leak status purely via amber/brass icon,
    /// pulsing warning ring, and remaining tick counter. ZERO red blood droplets or splatter.
    /// </summary>
    public sealed class BleedBadgeView : MonoBehaviour
    {
        public const bool HasVisualBlood = false;

        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private Image leakGearIcon;
        [SerializeField] private Image pulsingRing;
        [SerializeField] private Text ticksRemainingText;
        [SerializeField] private Color amberAlertColor = new Color(1.00f, 0.72f, 0.16f, 1.00f);
        [SerializeField] private Color brassPulseColor = new Color(0.95f, 0.52f, 0.14f, 0.85f);

        private bool _active;

        public void SetState(bool active, int ticksRemaining)
        {
            _active = active;
            if (badgeRoot != null) badgeRoot.SetActive(active);
            if (ticksRemainingText != null)
            {
                ticksRemainingText.text = active && ticksRemaining > 0 ? ticksRemaining.ToString() : string.Empty;
            }
            if (leakGearIcon != null) leakGearIcon.color = amberAlertColor;
        }

        private void Update()
        {
            if (!_active) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8.5f);
            if (pulsingRing != null)
            {
                float s = Mathf.Lerp(0.92f, 1.24f, pulse);
                pulsingRing.rectTransform.localScale = new Vector3(s, s, 1f);
                Color c = brassPulseColor;
                c.a = Mathf.Lerp(0.9f, 0.25f, pulse);
                pulsingRing.color = c;
            }
            if (leakGearIcon != null)
            {
                leakGearIcon.rectTransform.Rotate(0f, 0f, -45f * Time.deltaTime);
            }
        }
    }
}

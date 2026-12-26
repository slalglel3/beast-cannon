using UnityEngine;
using UnityEngine.UI;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.UI
{
    /// <summary>
    /// Signature right-side 2-chamber glass orb split by a central VERTICAL brass divider:
    /// - Left chamber: HP liquid wave (turns pulsing amber/brass leak alert on Shark BleedStatusEffect — ZERO red blood!)
    /// - Right chamber: FUEL liquid wave (teal/amber energy; shows Surface! warning badge when Mole exceeds 3 underground turns)
    /// </summary>
    public sealed class DualChamberOrbView : MonoBehaviour
    {
        [Header("Liquid Chamber Masks / Images")]
        [SerializeField] private Image hpLiquidFill;
        [SerializeField] private Image fuelLiquidFill;
        [SerializeField] private RectTransform hpWaveSurface;
        [SerializeField] private RectTransform fuelWaveSurface;
        [SerializeField] private RectTransform verticalBrassDivider;
        [SerializeField] private Image glossyDomeOverlay;

        [Header("Readouts")]
        [SerializeField] private Text hpValueText;
        [SerializeField] private Text fuelValueText;

        [Header("Bloodless BleedAlert & Surface Indicators")]
        [SerializeField] private Image hpChamberAlertRim;
        [SerializeField] private GameObject hpBleedLeakIcon;
        [SerializeField] private GameObject fuelSurfaceWarningBadge;

        [Header("Palette")]
        [SerializeField] private Color hpNormalColor = new Color(0.92f, 0.30f, 0.28f, 0.90f);
        [SerializeField] private Color hpBleedAlertWaveColor = new Color(0.96f, 0.62f, 0.16f, 0.94f);
        [SerializeField] private Color hpBleedRimColor = new Color(1.00f, 0.72f, 0.18f, 1.00f);
        [SerializeField] private Color fuelNormalColor = new Color(0.14f, 0.80f, 0.86f, 0.90f);
        [SerializeField] private Color fuelLowColor = new Color(0.96f, 0.66f, 0.18f, 0.92f);

        private float _hpTarget01 = 1f;
        private float _hpCurrent01 = 1f;
        private float _fuelTarget01 = 1f;
        private float _fuelCurrent01 = 1f;
        private bool _hasBleedAlert;
        private bool _mustSurface;

        public void SetHp(float hp, float maxHp, bool bleedAlert = false)
        {
            _hpTarget01 = maxHp > 0.01f ? Mathf.Clamp01(hp / maxHp) : 0f;
            _hasBleedAlert = bleedAlert;
            if (hpValueText != null)
            {
                hpValueText.text = Mathf.RoundToInt(Mathf.Max(0f, hp)).ToString();
            }
            if (hpBleedLeakIcon != null)
            {
                hpBleedLeakIcon.SetActive(bleedAlert);
            }
        }

        public void SetFuel(float fuel, float maxFuel, bool mustSurface = false)
        {
            _fuelTarget01 = maxFuel > 0.01f ? Mathf.Clamp01(fuel / maxFuel) : 0f;
            _mustSurface = mustSurface;
            if (fuelValueText != null)
            {
                fuelValueText.text = $"{Mathf.RoundToInt(_fuelTarget01 * 100f)}%";
            }
            if (fuelSurfaceWarningBadge != null)
            {
                fuelSurfaceWarningBadge.SetActive(mustSurface);
            }
        }

        public void ApplySnapshot(MotionSnapshotDto snap)
        {
            if (snap == null) return;
            SetHp(snap.hp, snap.maxHp, snap.hasBleedAlert);
            SetFuel(snap.fuel, snap.maxFuel, snap.mustSurface);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            _hpCurrent01 = Mathf.Lerp(_hpCurrent01, _hpTarget01, dt * 6f);
            _fuelCurrent01 = Mathf.Lerp(_fuelCurrent01, _fuelTarget01, dt * 8f);

            if (hpLiquidFill != null)
            {
                hpLiquidFill.fillAmount = _hpCurrent01;
                if (_hasBleedAlert)
                {
                    // Bloodless amber/brass leak shimmer inside the HP chamber
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7.5f);
                    hpLiquidFill.color = Color.Lerp(hpNormalColor, hpBleedAlertWaveColor, 0.4f + 0.55f * pulse);
                }
                else
                {
                    hpLiquidFill.color = hpNormalColor;
                }
            }

            if (fuelLiquidFill != null)
            {
                fuelLiquidFill.fillAmount = _fuelCurrent01;
                fuelLiquidFill.color = _fuelCurrent01 < 0.25f || _mustSurface
                    ? Color.Lerp(fuelNormalColor, fuelLowColor, 0.65f + 0.35f * Mathf.Sin(t * 8f))
                    : fuelNormalColor;
            }

            if (hpChamberAlertRim != null)
            {
                hpChamberAlertRim.enabled = _hasBleedAlert;
                if (_hasBleedAlert)
                {
                    Color c = hpBleedRimColor;
                    c.a = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 9f));
                    hpChamberAlertRim.color = c;
                }
            }

            // Gentle independent slosh tilt on each chamber surface
            if (hpWaveSurface != null)
            {
                hpWaveSurface.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.1f) * 4.5f);
            }
            if (fuelWaveSurface != null)
            {
                fuelWaveSurface.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.8f + 1.4f) * 4.0f);
            }
        }
    }
}

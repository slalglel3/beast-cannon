using UnityEngine;
using UnityEngine.UI;

namespace BeastCannon.UnityClient.UI
{
    /// <summary>
    /// Curved 0% - 50% - 100% arc power gauge with BOTH:
    /// - Orange primary needle (live charge power)
    /// - Green previous-shot marker (last turn's fire power locked in place)
    /// </summary>
    public sealed class ArcPowerGaugeView : MonoBehaviour
    {
        [SerializeField] private RectTransform mainOrangeNeedle;
        [SerializeField] private RectTransform previousGreenMarker;
        [SerializeField] private Text powerPercentText;
        [SerializeField] private float minAngleDeg = 135f;   // 0% (left)
        [SerializeField] private float maxAngleDeg = -135f;  // 100% (right)

        private float _currentPower01;
        private float _previousPower01 = -1f;

        public void SetPower(float power01)
        {
            _currentPower01 = Mathf.Clamp01(power01);
            UpdateNeedle(mainOrangeNeedle, _currentPower01);
            if (powerPercentText != null)
            {
                powerPercentText.text = $"{Mathf.RoundToInt(_currentPower01 * 100f)}%";
            }
        }

        public void RecordPreviousShot(float power01)
        {
            _previousPower01 = Mathf.Clamp01(power01);
            if (previousGreenMarker != null)
            {
                previousGreenMarker.gameObject.SetActive(true);
                UpdateNeedle(previousGreenMarker, _previousPower01);
            }
        }

        public void ClearPreviousShot()
        {
            _previousPower01 = -1f;
            if (previousGreenMarker != null) previousGreenMarker.gameObject.SetActive(false);
        }

        private void UpdateNeedle(RectTransform needle, float norm)
        {
            if (needle == null) return;
            float angle = Mathf.Lerp(minAngleDeg, maxAngleDeg, norm);
            needle.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}

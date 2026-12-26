using System;
using UnityEngine;
using UnityEngine.UI;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.UI
{
    /// <summary>
    /// Brass mechanical Gear D-Pad on the bottom-left HUD:
    /// Left/Right moves unit and rotates the gear teeth, Up/Down adjusts aim angle with hold acceleration,
    /// Center circular button fires or triggers species context action (Turtle Mode, Mole Burrow, etc.).
    /// </summary>
    public sealed class GearDPadController : MonoBehaviour
    {
        [SerializeField] private RectTransform gearWheel;
        [SerializeField] private Text centerActionLabel;
        [SerializeField] private Image centerActionIcon;
        [SerializeField] private float aimDegPerSecond = 26f;
        [SerializeField] private float aimAccelFactor = 2.1f;

        public event Action<float> OnMoveInput;          // -1 left, +1 right
        public event Action<float> OnAimDeltaDegrees;    // +/- degrees
        public event Action OnCenterActionPressed;

        private float _moveDir;
        private float _aimDir;
        private float _aimHoldTime;

        public void SetMoveInput(float dir) => _moveDir = Mathf.Clamp(dir, -1f, 1f);

        public void SetAimInput(float dir)
        {
            _aimDir = Mathf.Clamp(dir, -1f, 1f);
            if (Mathf.Approximately(_aimDir, 0f)) _aimHoldTime = 0f;
        }

        public void TriggerCenterAction() => OnCenterActionPressed?.Invoke();

        public void ConfigureContextButton(string speciesId, bool altActive = false)
        {
            if (centerActionLabel == null) return;
            switch (speciesId)
            {
                case RobotSpeciesIds.Turtle:
                    centerActionLabel.text = altActive ? "ATK" : "DEF";
                    break;
                case RobotSpeciesIds.Mole:
                    centerActionLabel.text = altActive ? "UP" : "DIG";
                    break;
                case RobotSpeciesIds.Eagle:
                    centerActionLabel.text = altActive ? "LAND" : "FLY";
                    break;
                case RobotSpeciesIds.Leopard:
                    centerActionLabel.text = "JUMP";
                    break;
                case RobotSpeciesIds.Crocodile:
                    centerActionLabel.text = "BITE";
                    break;
                case RobotSpeciesIds.Shark:
                    centerActionLabel.text = "LEAP";
                    break;
                default:
                    centerActionLabel.text = "FIRE";
                    break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Mathf.Abs(_moveDir) > 0.01f)
            {
                OnMoveInput?.Invoke(_moveDir);
                if (gearWheel != null)
                {
                    gearWheel.Rotate(0f, 0f, -_moveDir * 120f * dt);
                }
            }

            if (Mathf.Abs(_aimDir) > 0.01f)
            {
                _aimHoldTime += dt;
                float accel = Mathf.Lerp(1f, aimAccelFactor, Mathf.Clamp01(_aimHoldTime / 1.2f));
                OnAimDeltaDegrees?.Invoke(_aimDir * aimDegPerSecond * accel * dt);
            }
        }
    }
}

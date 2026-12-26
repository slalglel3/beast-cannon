using System;
using UnityEngine;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Procedural biomechanical gait pose computed every frame for any of the 12 species + wolf_pup.
    /// Drives articulated rig transforms (body, head, turret, jaw, neck, tail, wings, legs, dirt mound).
    /// </summary>
    [Serializable]
    public struct GaitPoseOutput
    {
        public Vector2 bodyOffsetPx;
        public float bodyPitchDeg;
        public Vector2 bodyScale;        // squash & stretch
        public float headPitchDeg;
        public Vector2 headOffsetPx;
        public float neckFlexDeg;
        public float tailWaveDeg;
        public float tailShearX;
        public float wingFlapDeg;
        public float earFlapDeg;
        public float trunkSwingDeg;
        public float spineFlexShear;
        public float legStride0;         // front-left
        public float legStride1;         // front-right
        public float legStride2;         // back-left
        public float legStride3;         // back-right
        public float shellRetract01;     // Turtle defense mode (0=open, 1=retracted)
        public float burrowDepth01;      // Mole underground depth
        public float swimWavePhase;      // Shark / Crocodile lateral S-wave
        public float jumpStretch01;      // Leopard / Shark breach arc
        public float thrashShakeDeg;     // Crocodile bite-and-thrash swing
        public float dustEmissionRate;   // Ground dust / soil pebbles / splash wake
        public bool emitStepCue;
        public bool emitTremorShake;     // Elephant heavy stomp
    }

    public sealed class AnimalGaitController : MonoBehaviour
    {
        [Header("Species Config")]
        [SerializeField] private string speciesId = RobotSpeciesIds.Lion;
        [SerializeField] private float cycleHzOverride = 0f;

        [Header("Runtime Motion State")]
        [SerializeField] private float moveSpeedNormalized; // 0 = idle, 1 = full move
        [SerializeField] private float slopeDeg;
        [SerializeField] private bool isGrounded = true;
        [SerializeField] private bool isAirborne;
        [SerializeField] private bool isCrashing;
        [SerializeField] private bool isSwimming;
        [SerializeField] private bool isBreaching;
        [SerializeField] private bool isJumping;
        [SerializeField] private bool isBurrowing;
        [SerializeField] private bool isShellRetracted;
        [SerializeField] private bool isThrashing;
        [SerializeField] private float verticalVelocity;

        public GaitPoseOutput CurrentPose { get; private set; }
        public float PhaseRadians => _phase;
        public string SpeciesId => speciesId;

        private float _phase;
        private int _lastStepHalfCycle = -1;
        private float _shellRetractBlend;
        private float _burrowBlend;
        private float _idleTime;
        private float _crashSpinDeg;

        public void SetSpecies(string newSpeciesId, AnimationProfileDto profile = null)
        {
            speciesId = string.IsNullOrEmpty(newSpeciesId) ? RobotSpeciesIds.Lion : newSpeciesId.ToLowerInvariant();
            if (profile != null && profile.cycleHz > 0.1f)
            {
                cycleHzOverride = profile.cycleHz;
            }
        }

        public void SetMotionState(
            float speedNorm,
            float terrainSlopeDeg,
            bool grounded,
            bool airborne,
            bool crashing,
            bool swimming,
            bool breaching,
            bool jumping,
            bool burrowing,
            bool shellRetracted,
            bool thrashing,
            float velY = 0f)
        {
            moveSpeedNormalized = Mathf.Clamp01(speedNorm);
            slopeDeg = terrainSlopeDeg;
            isGrounded = grounded;
            isAirborne = airborne;
            isCrashing = crashing;
            isSwimming = swimming;
            isBreaching = breaching;
            isJumping = jumping;
            isBurrowing = burrowing;
            isShellRetracted = shellRetracted;
            isThrashing = thrashing;
            verticalVelocity = velY;
        }

        private void Update()
        {
            CurrentPose = Evaluate(Time.deltaTime);
        }

        public GaitPoseOutput Evaluate(float dt)
        {
            _idleTime += dt;
            float baseHz = cycleHzOverride > 0.1f ? cycleHzOverride : GetDefaultCycleHz(speciesId);
            float activeRate = isAirborne ? 1.0f
                : isSwimming ? 0.65f + moveSpeedNormalized * 0.75f
                : Mathf.Lerp(0.18f, 1.0f, moveSpeedNormalized);

            _phase += dt * baseHz * activeRate * Mathf.PI * 2f;

            // Smooth transitions for state-driven poses
            float targetRetract = isShellRetracted ? 1f : 0f;
            _shellRetractBlend = Mathf.MoveTowards(_shellRetractBlend, targetRetract, dt * 3.8f);

            float targetBurrow = isBurrowing ? 1f : 0f;
            _burrowBlend = Mathf.MoveTowards(_burrowBlend, targetBurrow, dt * 3.2f);

            int halfCycle = Mathf.FloorToInt(_phase / Mathf.PI);
            bool crossedStep = (moveSpeedNormalized > 0.12f || isBurrowing) && halfCycle != _lastStepHalfCycle;
            if (crossedStep) _lastStepHalfCycle = halfCycle;

            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);
            float s2 = Mathf.Sin(_phase * 2f);
            float c2 = Mathf.Cos(_phase * 2f);
            float m = moveSpeedNormalized;

            var pose = new GaitPoseOutput
            {
                bodyScale = Vector2.one,
                shellRetract01 = _shellRetractBlend,
                burrowDepth01 = _burrowBlend,
                swimWavePhase = _phase,
                emitStepCue = crossedStep
            };

            switch (speciesId)
            {
                case RobotSpeciesIds.Lion:
                    // Predatory shoulder-rolling stride + proud mane/head sway
                    pose.bodyOffsetPx = new Vector2(s * 1.4f * m, Mathf.Abs(s) * 4.8f * m + Mathf.Sin(_idleTime * 2.1f) * 1.2f);
                    pose.bodyPitchDeg = c * 3.2f * m + slopeDeg * 0.85f;
                    pose.headPitchDeg = -c * 2.4f * m + Mathf.Sin(_idleTime * 1.3f) * 2.2f;
                    pose.tailWaveDeg = Mathf.Sin(_phase * 0.7f - 0.8f) * (8f + 10f * m);
                    pose.spineFlexShear = c * 0.045f * m;
                    pose.legStride0 = s * 14f * m;
                    pose.legStride1 = -s * 14f * m;
                    pose.legStride2 = Mathf.Sin(_phase + 0.9f) * 13f * m;
                    pose.legStride3 = -Mathf.Sin(_phase + 0.9f) * 13f * m;
                    pose.bodyScale = new Vector2(1f + c2 * 0.025f * m, 1f - c2 * 0.02f * m);
                    pose.dustEmissionRate = m * 6f;
                    break;

                case RobotSpeciesIds.Giraffe:
                    // Long-leg pacing amble (same-side legs swing together) + graceful neck counter-bob
                    pose.bodyOffsetPx = new Vector2(0f, Mathf.Abs(s) * 3.4f * m + Mathf.Sin(_idleTime * 1.4f) * 0.9f);
                    pose.bodyPitchDeg = s * 2.6f * m + slopeDeg * 0.45f; // High slope stability
                    pose.neckFlexDeg = -s * 6.5f * m + Mathf.Sin(_idleTime * 1.1f) * 3.5f;
                    pose.headOffsetPx = new Vector2(s * 2.2f * m, -Mathf.Abs(c) * 2.5f * m);
                    pose.headPitchDeg = s * 3.0f * m;
                    pose.tailWaveDeg = Mathf.Sin(_idleTime * 3.2f) * (6f + 6f * m);
                    pose.legStride0 = s * 18f * m;
                    pose.legStride2 = s * 18f * m; // lateral amble pair
                    pose.legStride1 = -s * 18f * m;
                    pose.legStride3 = -s * 18f * m;
                    pose.dustEmissionRate = m * 3.5f;
                    break;

                case RobotSpeciesIds.Elephant:
                    // Heavy 4-beat stomp, ear flap, pendulum trunk swing, tremor impact pulse on foot strike!
                    float stompWave = Mathf.Pow(Mathf.Abs(s), 0.7f);
                    float footImpact = Mathf.Clamp01(1f - Mathf.Abs(c) * 5.0f) * m;
                    pose.bodyOffsetPx = new Vector2(0f, stompWave * 3.6f * m - footImpact * 2.2f + Mathf.Sin(_idleTime * 1.1f) * 0.8f);
                    pose.bodyPitchDeg = c * 2.4f * m + slopeDeg * 0.8f;
                    pose.bodyScale = new Vector2(1f + footImpact * 0.045f, 1f - footImpact * 0.055f);
                    pose.trunkSwingDeg = Mathf.Sin(_phase - 0.6f) * (10f + 16f * m) + Mathf.Sin(_idleTime * 1.3f) * 6f;
                    pose.earFlapDeg = Mathf.Sin(_idleTime * 2.4f) * 8f + c2 * 7f * m;
                    pose.headPitchDeg = c * 2.0f * m;
                    pose.tailWaveDeg = Mathf.Sin(_idleTime * 2.6f) * 7f;
                    pose.legStride0 = Mathf.Sin(_phase) * 9f * m;
                    pose.legStride2 = Mathf.Sin(_phase + Mathf.PI * 0.5f) * 9f * m;
                    pose.legStride1 = Mathf.Sin(_phase + Mathf.PI) * 9f * m;
                    pose.legStride3 = Mathf.Sin(_phase + Mathf.PI * 1.5f) * 9f * m;
                    pose.dustEmissionRate = m * 14f + footImpact * 25f;
                    pose.emitTremorShake = crossedStep && m > 0.2f;
                    break;

                case RobotSpeciesIds.Turtle:
                    // Deliberate waddle + smooth head/limb retraction into armored shell in Defense mode
                    float openAmt = 1f - _shellRetractBlend;
                    pose.bodyOffsetPx = new Vector2(s * 1.1f * m * openAmt, Mathf.Abs(s2) * 1.6f * m * openAmt);
                    pose.bodyPitchDeg = s * 3.2f * m * openAmt + slopeDeg * Mathf.Lerp(0.85f, 0.45f, _shellRetractBlend);
                    pose.headOffsetPx = new Vector2(-_shellRetractBlend * 14f, _shellRetractBlend * 4f);
                    pose.headPitchDeg = Mathf.Sin(_idleTime * 1.6f) * 2.5f * openAmt;
                    pose.legStride0 = s * 6f * m * openAmt;
                    pose.legStride1 = -s * 6f * m * openAmt;
                    pose.legStride2 = -s * 5f * m * openAmt;
                    pose.legStride3 = s * 5f * m * openAmt;
                    pose.bodyScale = new Vector2(1f + _shellRetractBlend * 0.04f, 1f - _shellRetractBlend * 0.07f);
                    pose.dustEmissionRate = m * 2.5f * openAmt;
                    break;

                case RobotSpeciesIds.Chameleon:
                    // Iconic jerky leaf-step rocking sway (forward-back hesitation) + spiral tail flex + eye scan
                    float jerk = Mathf.Sin(_phase) + 0.45f * Mathf.Sin(_phase * 3f);
                    pose.bodyOffsetPx = new Vector2(jerk * 2.4f * m, Mathf.Abs(s2) * 2.0f * m);
                    pose.bodyPitchDeg = MathSignSmooth(s) * 2.8f * m + slopeDeg * 0.7f;
                    pose.tailWaveDeg = Mathf.Sin(_idleTime * 1.9f + _phase * 0.4f) * 14f;
                    pose.headPitchDeg = Mathf.Sin(_idleTime * 2.7f) * 2.8f;
                    pose.legStride0 = jerk * 7f * m;
                    pose.legStride1 = -jerk * 7f * m;
                    pose.legStride2 = -jerk * 7f * m;
                    pose.legStride3 = jerk * 7f * m;
                    pose.dustEmissionRate = m * 1.5f;
                    break;

                case RobotSpeciesIds.Leopard:
                    // Sleek low prowling trot + dramatic parabolic jump stretch/squash
                    if (isJumping)
                    {
                        float vyNorm = Mathf.Clamp(verticalVelocity / 400f, -1f, 1f);
                        pose.jumpStretch01 = 1f;
                        pose.bodyPitchDeg = -vyNorm * 26f;
                        pose.bodyScale = new Vector2(1.16f - Mathf.Abs(vyNorm) * 0.04f, 0.88f + Mathf.Abs(vyNorm) * 0.06f);
                        pose.tailWaveDeg = vyNorm * 24f;
                        pose.legStride0 = 18f;
                        pose.legStride1 = 14f;
                        pose.legStride2 = -18f;
                        pose.legStride3 = -14f;
                    }
                    else
                    {
                        pose.bodyOffsetPx = new Vector2(s * 2.0f * m, Mathf.Abs(s2) * 3.8f * m - 1.5f * m);
                        pose.bodyPitchDeg = c2 * 3.8f * m + slopeDeg * 0.9f;
                        pose.spineFlexShear = c * 0.075f * m;
                        pose.tailWaveDeg = Mathf.Sin(_phase * 0.8f - 1.1f) * (12f + 16f * m);
                        pose.headPitchDeg = -c * 1.8f * m;
                        pose.legStride0 = s * 17f * m;
                        pose.legStride1 = -s * 17f * m;
                        pose.legStride2 = -s * 17f * m;
                        pose.legStride3 = s * 17f * m;
                        pose.bodyScale = new Vector2(1f + s2 * 0.04f * m, 1f - s2 * 0.03f * m);
                        pose.dustEmissionRate = m * 7f;
                    }
                    break;

                case RobotSpeciesIds.Eagle:
                    // Dynamic wingbeat / thermal glide / frantic crash-tumble when shot airborne
                    if (isCrashing)
                    {
                        _crashSpinDeg += dt * 420f;
                        pose.bodyPitchDeg = _crashSpinDeg;
                        pose.wingFlapDeg = Mathf.Sin(_idleTime * 28f) * 45f;
                        pose.bodyScale = new Vector2(0.94f, 1.06f);
                        pose.dustEmissionRate = 18f;
                    }
                    else
                    {
                        _crashSpinDeg = 0f;
                        bool glidePhase = isAirborne && Mathf.Sin(_idleTime * 0.7f) > 0.45f;
                        float flap = glidePhase
                            ? Mathf.Sin(_idleTime * 2.0f) * 6f
                            : Mathf.Sin(_phase * (isAirborne ? 1.5f : 0.6f)) * (isAirborne ? 32f : 12f);
                        pose.wingFlapDeg = flap;
                        pose.bodyOffsetPx = new Vector2(0f, isAirborne ? -Mathf.Cos(_phase * 1.5f) * 6.5f : Mathf.Abs(s) * 2.6f * m);
                        pose.bodyPitchDeg = isAirborne ? Mathf.Sin(_phase * 1.5f - 0.5f) * 7f - m * 6f : slopeDeg * 0.6f;
                        pose.headPitchDeg = Mathf.Sin(_idleTime * 2.3f) * 4f;
                        pose.tailWaveDeg = Mathf.Sin(_phase * 0.9f) * 9f;
                        pose.legStride0 = isAirborne ? -10f : s * 8f * m;
                        pose.legStride1 = isAirborne ? -10f : -s * 8f * m;
                    }
                    break;

                case RobotSpeciesIds.Rhinoceros:
                    // Heavy armored trot -> thunderous snorting charge gallop at higher speed
                    float gallop = Mathf.Clamp01((m - 0.45f) * 1.8f);
                    pose.bodyOffsetPx = new Vector2(c * 1.5f * m, Mathf.Abs(s) * (3.5f + 2.8f * gallop) * m);
                    pose.bodyPitchDeg = Mathf.Sin(_phase - 0.3f) * (3.8f + 4.5f * gallop) * m + slopeDeg * 0.85f;
                    pose.headPitchDeg = -Mathf.Abs(s) * 4.5f * gallop + Mathf.Sin(_idleTime * 1.7f) * 2f;
                    pose.bodyScale = new Vector2(1f + c2 * 0.035f * m, 1f - c2 * 0.03f * m);
                    pose.legStride0 = s * (10f + 5f * gallop) * m;
                    pose.legStride1 = Mathf.Lerp(-s, s * 0.85f, gallop) * 11f * m;
                    pose.legStride2 = Mathf.Lerp(-s, -s * 0.9f, gallop) * 11f * m;
                    pose.legStride3 = s * (10f + 5f * gallop) * m;
                    pose.earFlapDeg = Mathf.Sin(_idleTime * 4.1f) * 6f;
                    pose.dustEmissionRate = m * (9f + 16f * gallop);
                    break;

                case RobotSpeciesIds.Crocodile:
                    // Low sinuous belly-crawl + wide lateral tail S-sweep + violent thrash/throw shake
                    pose.thrashShakeDeg = isThrashing ? Mathf.Sin(_idleTime * 34f) * 18f : 0f;
                    pose.bodyOffsetPx = new Vector2(s * 1.5f * m, Mathf.Abs(s) * 1.4f * m);
                    pose.bodyPitchDeg = slopeDeg * 0.9f + pose.thrashShakeDeg * 0.35f;
                    pose.spineFlexShear = s * (0.045f + 0.055f * m);
                    pose.tailWaveDeg = s * (10f + 18f * m) + (isThrashing ? Mathf.Sin(_idleTime * 29f) * 22f : 0f);
                    pose.tailShearX = s * 0.14f * (0.4f + 0.6f * m);
                    pose.headPitchDeg = pose.thrashShakeDeg * 0.55f + Mathf.Sin(_idleTime * 1.2f) * 1.5f;
                    pose.legStride0 = s * 10f * m;
                    pose.legStride1 = -s * 10f * m;
                    pose.legStride2 = -s * 10f * m;
                    pose.legStride3 = s * 10f * m;
                    pose.dustEmissionRate = m * (isSwimming ? 12f : 4f);
                    break;

                case RobotSpeciesIds.Wolf:
                    // Brisk agile trot + alert ear perk + bristling bushy tail sweep
                    pose.bodyOffsetPx = new Vector2(0f, Mathf.Abs(s2) * 3.8f * m + Mathf.Sin(_idleTime * 2.5f) * 1.0f);
                    pose.bodyPitchDeg = c * 3.0f * m + slopeDeg * 0.9f;
                    pose.tailWaveDeg = Mathf.Sin(_phase * 0.9f - 0.7f) * (10f + 12f * m);
                    pose.earFlapDeg = Mathf.Sin(_idleTime * 3.8f) * 5.5f;
                    pose.headPitchDeg = -c * 1.8f * m;
                    pose.legStride0 = s * 15f * m;
                    pose.legStride1 = -s * 15f * m;
                    pose.legStride2 = -s * 15f * m;
                    pose.legStride3 = s * 15f * m;
                    pose.dustEmissionRate = m * 5.5f;
                    break;

                case RobotSpeciesIds.WolfPup:
                    // Energetic bouncy hop-trot away from mother wolf
                    pose.bodyOffsetPx = new Vector2(0f, Mathf.Abs(s) * 5.5f * (0.4f + 0.6f * m));
                    pose.bodyPitchDeg = c * 6.5f * (0.4f + 0.6f * m) + slopeDeg * 0.9f;
                    pose.tailWaveDeg = Mathf.Sin(_phase * 1.8f) * 20f;
                    pose.legStride0 = s * 12f * m;
                    pose.legStride1 = -s * 12f * m;
                    pose.legStride2 = -s * 12f * m;
                    pose.legStride3 = s * 12f * m;
                    pose.dustEmissionRate = m * 4f;
                    break;

                case RobotSpeciesIds.Mole:
                    // Fast scrabbling dig claw cycle + bubbling soil mound pop-out depth
                    float scrabble = Mathf.Sin(_phase * 1.9f);
                    pose.bodyOffsetPx = new Vector2(scrabble * 1.6f * (m + _burrowBlend * 0.6f), Mathf.Abs(s2) * 2.2f * m - _burrowBlend * 18f);
                    pose.bodyPitchDeg = s * 3.5f * (m + _burrowBlend * 0.4f) + slopeDeg * 0.6f;
                    pose.headPitchDeg = Mathf.Sin(_phase * 1.3f) * 4f;
                    pose.legStride0 = scrabble * 16f * (0.25f + 0.75f * m + _burrowBlend * 0.5f);
                    pose.legStride1 = -scrabble * 16f * (0.25f + 0.75f * m + _burrowBlend * 0.5f);
                    pose.legStride2 = -scrabble * 11f * m;
                    pose.legStride3 = scrabble * 11f * m;
                    pose.dustEmissionRate = _burrowBlend > 0.2f ? 18f + m * 14f : m * 8f;
                    break;

                case RobotSpeciesIds.Shark:
                    // Lateral S-wave propulsion + pectoral/tail thrust + dramatic breaching arc
                    float wave = Mathf.Sin(_phase * 1.25f);
                    if (isBreaching)
                    {
                        float vyNorm = Mathf.Clamp(verticalVelocity / 380f, -1f, 1f);
                        pose.jumpStretch01 = 1f;
                        pose.bodyPitchDeg = -vyNorm * 38f;
                        pose.tailWaveDeg = wave * 28f;
                        pose.bodyScale = new Vector2(1.12f, 0.90f);
                        pose.dustEmissionRate = 24f;
                    }
                    else
                    {
                        float swimGain = isSwimming ? 1.0f : 0.35f; // Flops slightly harder on dry land
                        pose.bodyOffsetPx = new Vector2(0f, Mathf.Sin(_phase * 0.8f) * 3.2f * swimGain);
                        pose.bodyPitchDeg = Mathf.Cos(_phase * 0.8f) * (isSwimming ? 4.5f : 7.5f) + slopeDeg * 0.3f;
                        pose.spineFlexShear = wave * 0.09f * swimGain;
                        pose.tailWaveDeg = wave * (14f + 16f * m) * swimGain;
                        pose.tailShearX = wave * 0.16f;
                        pose.dustEmissionRate = isSwimming ? m * 14f : 2f;
                    }
                    break;
            }

            return pose;
        }

        private static float MathSignSmooth(float x) => Mathf.Clamp(x * 2.5f, -1f, 1f);

        private static float GetDefaultCycleHz(string id)
        {
            switch (id)
            {
                case RobotSpeciesIds.Lion: return 2.1f;
                case RobotSpeciesIds.Giraffe: return 1.35f;
                case RobotSpeciesIds.Elephant: return 1.05f;
                case RobotSpeciesIds.Turtle: return 1.15f;
                case RobotSpeciesIds.Chameleon: return 1.25f;
                case RobotSpeciesIds.Leopard: return 2.8f;
                case RobotSpeciesIds.Eagle: return 2.2f;
                case RobotSpeciesIds.Rhinoceros: return 1.95f;
                case RobotSpeciesIds.Crocodile: return 1.65f;
                case RobotSpeciesIds.Wolf: return 2.65f;
                case RobotSpeciesIds.WolfPup: return 3.8f;
                case RobotSpeciesIds.Mole: return 3.4f;
                case RobotSpeciesIds.Shark: return 1.85f;
                default: return 2.0f;
            }
        }
    }
}

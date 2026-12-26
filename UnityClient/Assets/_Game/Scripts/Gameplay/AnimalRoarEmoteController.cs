using System;
using UnityEngine;
using BeastCannon.UnityClient.Data;

namespace BeastCannon.UnityClient.Gameplay
{
    public enum VocalizationCueKind
    {
        None = 0,
        Roar,          // Lion
        SnortHum,      // Giraffe
        Trumpet,       // Elephant
        ShellHiss,     // Turtle
        TongueShimmer, // Chameleon
        GrowlHiss,     // Leopard
        Screech,       // Eagle
        SteamSnort,    // Rhinoceros
        JawSnap,       // Crocodile / Shark
        Howl,          // Wolf
        SurfacePant,   // Mole
        PupYip         // WolfPup
    }

    [Serializable]
    public struct RoarPoseOutput
    {
        public bool isActive;
        public VocalizationCueKind kind;
        public float intensity01;      // 0..1 envelope
        public float headTiltDeg;      // e.g. Wolf throws head back to howl, Elephant lifts trunk
        public float jawOpenDeg;
        public float trunkLiftDeg;
        public float crestRaise01;
        public float bodyPulseScale;   // chest expansion
        public float idleBreath01;
        public float idleBlink01;
        public float idleEarFlickDeg;
        public float eyeScanX;         // Chameleon independent dome eye
        public bool emitSonicRing;
        public bool emitSteamPuff;     // Rhinoceros snort
        public bool emitShimmerWave;   // Chameleon stealth/tongue
        public bool emitSparkSnap;     // Crocodile/Shark mechanical jaw snap
    }

    /// <summary>
    /// Drives periodic idle roars/vocalizations, combat/crit/summon roars, and subtle living idle
    /// behaviors (breathing, blinking, ear flicks, eye scan) for all 12 animals + wolf_pup.
    /// </summary>
    public sealed class AnimalRoarEmoteController : MonoBehaviour
    {
        [SerializeField] private string speciesId = RobotSpeciesIds.Lion;
        [SerializeField] private bool enableAutoIdleRoars = true;
        [SerializeField] private float minIdleIntervalSec = 4.5f;
        [SerializeField] private float maxIdleIntervalSec = 9.0f;

        public event Action<string, VocalizationCueKind> OnVocalizationTriggered;
        public RoarPoseOutput CurrentRoar { get; private set; }

        private float _activeTimer;
        private float _activeDuration = 1.0f;
        private float _nextIdleRoarIn = 4.0f;
        private float _idleClock;
        private float _nextBlinkIn = 2.6f;
        private float _blinkTimer;
        private bool _vfxEmittedForBurst;

        public void SetSpecies(string newSpeciesId, AnimationProfileDto profile = null)
        {
            speciesId = string.IsNullOrEmpty(newSpeciesId) ? RobotSpeciesIds.Lion : newSpeciesId.ToLowerInvariant();
            if (profile != null)
            {
                float interval = Mathf.Max(2.5f, profile.roarIntervalSec);
                minIdleIntervalSec = interval * 0.8f;
                maxIdleIntervalSec = interval * 1.35f;
                _activeDuration = Mathf.Max(0.45f, profile.roarDurationSec);
            }
            ScheduleNextIdleRoar();
        }

        /// <summary>
        /// Immediately triggers the species' signature roar, howl, trumpet, screech, snort, or jaw snap.
        /// </summary>
        public void TriggerRoar(float durationOverride = 0f)
        {
            _activeDuration = durationOverride > 0.1f ? durationOverride : GetDefaultRoarDuration(speciesId);
            _activeTimer = _activeDuration;
            _vfxEmittedForBurst = false;
            ScheduleNextIdleRoar();
            OnVocalizationTriggered?.Invoke(speciesId, GetCueKind(speciesId));
        }

        private void Start()
        {
            // Offset clock per instance so a parade doesn't roar in lockstep
            _idleClock = UnityEngine.Random.Range(0f, 10f);
            _nextIdleRoarIn = UnityEngine.Random.Range(1.8f, maxIdleIntervalSec);
        }

        private void Update()
        {
            CurrentRoar = Evaluate(Time.deltaTime);
        }

        public RoarPoseOutput Evaluate(float dt)
        {
            _idleClock += dt;

            // Idle blink
            _nextBlinkIn -= dt;
            if (_nextBlinkIn <= 0f)
            {
                _blinkTimer = 0.14f;
                _nextBlinkIn = UnityEngine.Random.Range(2.4f, 5.8f);
            }
            float blink01 = 0f;
            if (_blinkTimer > 0f)
            {
                _blinkTimer -= dt;
                blink01 = Mathf.Sin(Mathf.Clamp01(1f - _blinkTimer / 0.14f) * Mathf.PI);
            }

            // Periodic idle roar
            if (enableAutoIdleRoars && _activeTimer <= 0f)
            {
                _nextIdleRoarIn -= dt;
                if (_nextIdleRoarIn <= 0f)
                {
                    TriggerRoar();
                }
            }

            var output = new RoarPoseOutput
            {
                kind = GetCueKind(speciesId),
                idleBreath01 = 0.5f + 0.5f * Mathf.Sin(_idleClock * GetBreathHz(speciesId) * Mathf.PI * 2f),
                idleBlink01 = blink01,
                idleEarFlickDeg = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_idleClock * 1.9f)), 12f) * 14f,
                eyeScanX = speciesId == RobotSpeciesIds.Chameleon
                    ? Mathf.Sin(_idleClock * 1.7f) + 0.4f * Mathf.Cos(_idleClock * 3.1f)
                    : 0f,
                bodyPulseScale = 1f
            };

            if (_activeTimer <= 0f) return output;

            _activeTimer = Mathf.Max(0f, _activeTimer - dt);
            float t = 1f - (_activeTimer / Mathf.Max(0.01f, _activeDuration)); // 0 -> 1
            // Fast attack, sustained hold, smooth release
            float env = t < 0.18f
                ? Mathf.SmoothStep(0f, 1f, t / 0.18f)
                : (t < 0.72f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.72f) / 0.28f));

            output.isActive = true;
            output.intensity01 = env;

            bool firePeakVfx = !_vfxEmittedForBurst && t >= 0.16f;
            if (firePeakVfx) _vfxEmittedForBurst = true;

            switch (output.kind)
            {
                case VocalizationCueKind.Roar:
                    output.headTiltDeg = -15f * env;
                    output.jawOpenDeg = 28f * env;
                    output.bodyPulseScale = 1f + 0.08f * env + 0.03f * Mathf.Sin(t * 42f) * env;
                    output.emitSonicRing = firePeakVfx;
                    break;

                case VocalizationCueKind.SnortHum:
                    output.headTiltDeg = -12f * env;
                    output.jawOpenDeg = 8f * env;
                    output.bodyPulseScale = 1f + 0.04f * env;
                    output.emitSteamPuff = firePeakVfx;
                    break;

                case VocalizationCueKind.Trumpet:
                    output.headTiltDeg = -18f * env;
                    output.trunkLiftDeg = -62f * env;
                    output.jawOpenDeg = 16f * env;
                    output.bodyPulseScale = 1f + 0.09f * env;
                    output.emitSonicRing = firePeakVfx;
                    break;

                case VocalizationCueKind.ShellHiss:
                    output.headTiltDeg = -6f * env;
                    output.jawOpenDeg = 12f * env;
                    output.bodyPulseScale = 1f + 0.05f * env;
                    output.emitSteamPuff = firePeakVfx;
                    break;

                case VocalizationCueKind.TongueShimmer:
                    output.jawOpenDeg = 18f * env;
                    output.headTiltDeg = -4f * env;
                    output.emitShimmerWave = firePeakVfx;
                    break;

                case VocalizationCueKind.GrowlHiss:
                    output.headTiltDeg = 7f * env; // lowers head to stalk/growl
                    output.jawOpenDeg = 20f * env;
                    output.bodyPulseScale = 1f + 0.06f * env + 0.025f * Mathf.Sin(t * 50f) * env;
                    output.emitSonicRing = firePeakVfx;
                    break;

                case VocalizationCueKind.Screech:
                    output.headTiltDeg = -20f * env;
                    output.jawOpenDeg = 24f * env;
                    output.crestRaise01 = env;
                    output.bodyPulseScale = 1f + 0.07f * env;
                    output.emitSonicRing = firePeakVfx;
                    break;

                case VocalizationCueKind.SteamSnort:
                    output.headTiltDeg = 11f * env; // lowers horn menacingly
                    output.jawOpenDeg = 8f * env;
                    output.bodyPulseScale = 1f + 0.075f * env;
                    output.emitSteamPuff = firePeakVfx;
                    break;

                case VocalizationCueKind.JawSnap:
                    // Crisp chomp snap!
                    float snapCurve = t < 0.4f ? t / 0.4f : Mathf.Max(0f, 1f - (t - 0.4f) * 6f);
                    output.jawOpenDeg = 34f * snapCurve;
                    output.headTiltDeg = -10f * snapCurve;
                    output.bodyPulseScale = 1f + 0.06f * env;
                    output.emitSparkSnap = !_vfxEmittedForBurst && t >= 0.42f;
                    break;

                case VocalizationCueKind.Howl:
                    // Head tilted straight skyward for classic wolf howl
                    output.headTiltDeg = -34f * env;
                    output.jawOpenDeg = 22f * env;
                    output.bodyPulseScale = 1f + 0.07f * env;
                    output.emitSonicRing = firePeakVfx;
                    break;

                case VocalizationCueKind.SurfacePant:
                    output.headTiltDeg = -9f * Mathf.Abs(Mathf.Sin(t * 14f)) * env;
                    output.jawOpenDeg = 14f * Mathf.Abs(Mathf.Sin(t * 14f)) * env;
                    output.emitSteamPuff = firePeakVfx;
                    break;

                case VocalizationCueKind.PupYip:
                    output.headTiltDeg = -14f * env;
                    output.jawOpenDeg = 16f * env;
                    output.bodyPulseScale = 1f + 0.09f * env;
                    output.emitSonicRing = firePeakVfx;
                    break;
            }

            return output;
        }

        private void ScheduleNextIdleRoar()
        {
            _nextIdleRoarIn = UnityEngine.Random.Range(minIdleIntervalSec, maxIdleIntervalSec);
        }

        private static float GetBreathHz(string id)
        {
            switch (id)
            {
                case RobotSpeciesIds.Elephant:
                case RobotSpeciesIds.Turtle: return 0.28f;
                case RobotSpeciesIds.Giraffe:
                case RobotSpeciesIds.Rhinoceros: return 0.34f;
                case RobotSpeciesIds.WolfPup:
                case RobotSpeciesIds.Mole: return 0.65f;
                default: return 0.42f;
            }
        }

        private static float GetDefaultRoarDuration(string id)
        {
            switch (id)
            {
                case RobotSpeciesIds.Wolf: return 1.55f;
                case RobotSpeciesIds.Elephant: return 1.35f;
                case RobotSpeciesIds.Lion: return 1.25f;
                case RobotSpeciesIds.Eagle: return 1.0f;
                case RobotSpeciesIds.Crocodile:
                case RobotSpeciesIds.Shark: return 0.72f;
                default: return 0.95f;
            }
        }

        public static VocalizationCueKind GetCueKind(string id)
        {
            switch (id)
            {
                case RobotSpeciesIds.Lion: return VocalizationCueKind.Roar;
                case RobotSpeciesIds.Giraffe: return VocalizationCueKind.SnortHum;
                case RobotSpeciesIds.Elephant: return VocalizationCueKind.Trumpet;
                case RobotSpeciesIds.Turtle: return VocalizationCueKind.ShellHiss;
                case RobotSpeciesIds.Chameleon: return VocalizationCueKind.TongueShimmer;
                case RobotSpeciesIds.Leopard: return VocalizationCueKind.GrowlHiss;
                case RobotSpeciesIds.Eagle: return VocalizationCueKind.Screech;
                case RobotSpeciesIds.Rhinoceros: return VocalizationCueKind.SteamSnort;
                case RobotSpeciesIds.Crocodile: return VocalizationCueKind.JawSnap;
                case RobotSpeciesIds.Wolf: return VocalizationCueKind.Howl;
                case RobotSpeciesIds.Mole: return VocalizationCueKind.SurfacePant;
                case RobotSpeciesIds.Shark: return VocalizationCueKind.JawSnap;
                case RobotSpeciesIds.WolfPup: return VocalizationCueKind.PupYip;
                default: return VocalizationCueKind.Roar;
            }
        }
    }
}

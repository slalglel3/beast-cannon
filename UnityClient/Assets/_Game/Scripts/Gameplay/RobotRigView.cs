using System;
using UnityEngine;
using BeastCannon.UnityClient.Data;
using BeastCannon.UnityClient.UI;

namespace BeastCannon.UnityClient.Gameplay
{
    /// <summary>
    /// Binds multi-part rig transforms loaded from rig_manifest.json (body, turret, head, dirt_mound)
    /// and drives aiming, recoil, natural gait, roar/vocalization, stealth, shell retract, burrow,
    /// Eagle crash, Crocodile thrash, and strictly BLOODLESS BleedAlert badges.
    /// </summary>
    [RequireComponent(typeof(AnimalGaitController), typeof(AnimalRoarEmoteController))]
    public sealed class RobotRigView : MonoBehaviour
    {
        [Header("Rig Anchors")]
        [SerializeField] private Transform rigRoot;
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform turretPivot;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform dirtMoundRoot;

        [Header("Renderers")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SpriteRenderer turretRenderer;
        [SerializeField] private SpriteRenderer headRenderer;
        [SerializeField] private SpriteRenderer dirtMoundRenderer;
        [SerializeField] private BleedBadgeView bleedBadgeView;
        [SerializeField] private GameObject surfaceWarningBadge;
        [SerializeField] private GameObject stealthShimmerFx;

        [Header("Optional VFX Bridges")]
        [SerializeField] private ParticleSystem dustParticles;
        [SerializeField] private ParticleSystem steamParticles;
        [SerializeField] private AudioCueBridge audioBridge;
        [SerializeField] private SmartCameraController cameraController;

        public string EntityId { get; private set; }
        public string SpeciesId { get; private set; }
        public int TeamId { get; private set; }

        private AnimalGaitController _gait;
        private AnimalRoarEmoteController _roar;
        private Vector3 _baseBodyLocalPos;
        private Vector3 _baseHeadLocalPos;
        private Vector3 _baseTurretLocalPos;
        private float _recoilOffset;
        private float _currentAimDeg;
        private int _facingSign = 1;
        private float _currentAlpha = 1f;
        private bool _isLocalTeamViewer = true;
        private bool _hasBleedAlert;

        private void Awake()
        {
            _gait = GetComponent<AnimalGaitController>();
            _roar = GetComponent<AnimalRoarEmoteController>();
            if (bodyPivot != null) _baseBodyLocalPos = bodyPivot.localPosition;
            if (headPivot != null) _baseHeadLocalPos = headPivot.localPosition;
            if (turretPivot != null) _baseTurretLocalPos = turretPivot.localPosition;
            _roar.OnVocalizationTriggered += HandleVocalizationTriggered;
        }

        private void OnDestroy()
        {
            if (_roar != null) _roar.OnVocalizationTriggered -= HandleVocalizationTriggered;
        }

        public void BindFromManifest(
            string entityId,
            int teamId,
            RobotRigManifestEntry manifest,
            Sprite bodySprite,
            Sprite turretSprite,
            Sprite headSprite,
            Sprite dirtMoundSprite,
            AnimationProfileDto animProfile,
            bool viewerIsSameTeam)
        {
            EntityId = entityId;
            TeamId = teamId;
            SpeciesId = manifest != null ? manifest.id : RobotSpeciesIds.Lion;
            _isLocalTeamViewer = viewerIsSameTeam;

            _gait.SetSpecies(SpeciesId, animProfile);
            _roar.SetSpecies(SpeciesId, animProfile);

            if (bodyRenderer != null && bodySprite != null) bodyRenderer.sprite = bodySprite;
            if (turretRenderer != null)
            {
                turretRenderer.sprite = turretSprite;
                turretRenderer.enabled = turretSprite != null;
            }
            if (headRenderer != null)
            {
                headRenderer.sprite = headSprite;
                headRenderer.enabled = headSprite != null;
            }
            if (dirtMoundRenderer != null && dirtMoundSprite != null)
            {
                dirtMoundRenderer.sprite = dirtMoundSprite;
            }
            if (dirtMoundRoot != null) dirtMoundRoot.gameObject.SetActive(false);
        }

        public void ApplySnapshot(MotionSnapshotDto snap)
        {
            if (snap == null) return;
            _facingSign = snap.facingSign >= 0 ? 1 : -1;
            _currentAimDeg = snap.aimAngleDeg;
            transform.position = new Vector3(snap.x, snap.y, transform.position.z);

            if (rigRoot != null)
            {
                Vector3 ls = rigRoot.localScale;
                ls.x = Mathf.Abs(ls.x) * _facingSign;
                rigRoot.localScale = ls;
            }

            float speedNorm = Mathf.Clamp01(Mathf.Abs(snap.vx) / 90f);
            string mode = snap.locomotionMode ?? string.Empty;
            bool isCrash = string.Equals(mode, "Crash", StringComparison.OrdinalIgnoreCase);
            bool isBreach = string.Equals(mode, "Breach", StringComparison.OrdinalIgnoreCase);
            bool isJump = string.Equals(mode, "Jump", StringComparison.OrdinalIgnoreCase);
            bool isThrash = string.Equals(mode, "Thrash", StringComparison.OrdinalIgnoreCase);
            bool isSwim = snap.isSubmerged || string.Equals(mode, "Swim", StringComparison.OrdinalIgnoreCase);

            _gait.SetMotionState(
                speedNorm,
                snap.slopeDeg,
                snap.isGrounded,
                snap.isAirborne,
                isCrash,
                isSwim,
                isBreach,
                isJump,
                snap.isBurrowed,
                snap.isShellRetracted,
                isThrash,
                snap.vy);

            // Chameleon stealth alpha (teammates see translucent silhouette; enemies see hidden!)
            float targetAlpha = 1f;
            if (snap.isStealthed)
            {
                targetAlpha = _isLocalTeamViewer ? 0.38f : 0.04f;
            }
            _currentAlpha = Mathf.MoveTowards(_currentAlpha, targetAlpha, Time.deltaTime * 5f);
            ApplyAlpha(_currentAlpha);

            if (stealthShimmerFx != null)
            {
                stealthShimmerFx.SetActive(snap.isStealthed && _isLocalTeamViewer);
            }

            // Mole burrow mound + surface warning
            if (dirtMoundRoot != null)
            {
                dirtMoundRoot.gameObject.SetActive(snap.isBurrowed);
            }
            if (surfaceWarningBadge != null)
            {
                surfaceWarningBadge.SetActive(snap.mustSurface);
            }

            // Strictly BLOODLESS BleedAlert badge (Shark passive!)
            _hasBleedAlert = snap.hasBleedAlert;
            if (bleedBadgeView != null)
            {
                bleedBadgeView.SetState(_hasBleedAlert, snap.bleedTicksRemaining);
            }

            if (!string.IsNullOrEmpty(snap.activeRoarEvent) && snap.roarTimer > 0.05f)
            {
                _roar.TriggerRoar(snap.roarTimer);
            }
        }

        public void TriggerFireRecoil(float kickStrength = 0.28f)
        {
            _recoilOffset = Mathf.Max(_recoilOffset, kickStrength);
            audioBridge?.PlayFire(SpeciesId);
            cameraController?.AddShake(0.14f, 0.12f);
        }

        public void TriggerRoar(float durationOverride = 0f)
        {
            _roar.TriggerRoar(durationOverride);
        }

        public Vector3 GetMuzzleWorldPosition()
        {
            if (muzzlePoint != null) return muzzlePoint.position;
            if (turretPivot != null) return turretPivot.position;
            return transform.position;
        }

        private void LateUpdate()
        {
            GaitPoseOutput gait = _gait.CurrentPose;
            RoarPoseOutput roar = _roar.CurrentRoar;
            float dt = Time.deltaTime;

            // Recoil spring decay
            _recoilOffset = Mathf.MoveTowards(_recoilOffset, 0f, dt * 1.9f);

            const float pxToUnit = 1f / 64f;
            if (bodyPivot != null)
            {
                float breathScaleY = 1f + (roar.idleBreath01 - 0.5f) * 0.03f;
                bodyPivot.localPosition = _baseBodyLocalPos + new Vector3(
                    gait.bodyOffsetPx.x * pxToUnit,
                    gait.bodyOffsetPx.y * pxToUnit,
                    0f);
                bodyPivot.localRotation = Quaternion.Euler(0f, 0f, gait.bodyPitchDeg + roar.headTiltDeg * 0.18f);
                bodyPivot.localScale = new Vector3(
                    gait.bodyScale.x * roar.bodyPulseScale,
                    gait.bodyScale.y * breathScaleY * roar.bodyPulseScale,
                    1f);
            }

            if (headPivot != null)
            {
                headPivot.localPosition = _baseHeadLocalPos + new Vector3(
                    gait.headOffsetPx.x * pxToUnit,
                    gait.headOffsetPx.y * pxToUnit,
                    0f);
                headPivot.localRotation = Quaternion.Euler(0f, 0f, gait.headPitchDeg + roar.headTiltDeg);
            }

            if (turretPivot != null)
            {
                float localAim = _facingSign >= 0 ? _currentAimDeg : (180f - _currentAimDeg);
                Vector3 kickVec = new Vector3(-Mathf.Cos(localAim * Mathf.Deg2Rad) * _recoilOffset,
                    -Mathf.Sin(localAim * Mathf.Deg2Rad) * _recoilOffset, 0f);
                turretPivot.localPosition = _baseTurretLocalPos + kickVec;
                turretPivot.localRotation = Quaternion.Euler(0f, 0f, localAim);
            }

            if (gait.emitStepCue)
            {
                audioBridge?.PlayGaitStep(SpeciesId);
                if (dustParticles != null && gait.dustEmissionRate > 1f)
                {
                    dustParticles.Emit(Mathf.Clamp(Mathf.RoundToInt(gait.dustEmissionRate * 0.35f), 1, 8));
                }
            }

            if (gait.emitTremorShake)
            {
                cameraController?.AddShake(0.20f, 0.18f);
                audioBridge?.PlayTremor();
            }

            if (roar.emitSteamPuff && steamParticles != null)
            {
                steamParticles.Emit(8);
            }
        }

        private void HandleVocalizationTriggered(string species, VocalizationCueKind kind)
        {
            audioBridge?.PlayRoar(species, kind);
            if (kind == VocalizationCueKind.Roar || kind == VocalizationCueKind.Trumpet || kind == VocalizationCueKind.Howl)
            {
                cameraController?.AddShake(0.09f, 0.22f);
            }
        }

        private void ApplyAlpha(float alpha)
        {
            if (bodyRenderer != null)
            {
                var c = bodyRenderer.color;
                c.a = alpha;
                bodyRenderer.color = c;
            }
            if (turretRenderer != null)
            {
                var c = turretRenderer.color;
                c.a = alpha;
                turretRenderer.color = c;
            }
            if (headRenderer != null)
            {
                var c = headRenderer.color;
                c.a = alpha;
                headRenderer.color = c;
            }
        }
    }
}

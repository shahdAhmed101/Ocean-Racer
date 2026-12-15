using System.Collections;
using System.Collections.Generic;
using OceanRacer.Audio;
using OceanRacer.UI.Track1;
using OceanRacer.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace OceanRacer.Racing
{
    /// <summary>
    /// Coroutine-driven, VR-comfort-safe Track 1 Victory & Honoring Ceremony.
    /// Keeps CHR_004_FinHumanChild hidden during active racing, then upon Victory:
    /// 1. Lets the Vespa smoothly auto-brake (< 3 m/s^2).
    /// 2. Stages Fin and Sage facing each other (~1.36 m apart, angled toward viewer) on FinishStage_Anchor.
    /// 3. Smoothly detaches and moves the root OVRCameraRig to FinishCamera_Anchor (~2.8 m away at eye level)
    ///    WITHOUT ever locking or overriding CenterEyeAnchor head rotation.
    /// 4. Plays Sage's VO-18, Oceanic Reward Particle Stream (<= 40 URP particles), wrist timer 03:00 upgrade,
    ///    and reveals UI_004_RewardSummaryCard cleanly framed above/beside Fin and Sage.
    /// 5. Cleanly restores OVRCameraRig to VR_RiderOrigin, hides Fin, and resets Sage on Retry/Restart.
    /// </summary>
    [DisallowMultipleComponent]
    public class Track1VictoryCeremony : MonoBehaviour
    {
        private static readonly Color ColorOceanCyan  = new Color(0.000f, 0.706f, 0.847f, 1f); // #00B4D8
        private static readonly Color ColorOceanCoral = new Color(1.000f, 0.498f, 0.314f, 1f); // #FF7F50

        [Header("Character & Vehicle References")]
        [SerializeField] private Transform finCharacter;
        [SerializeField] private Animator finAnimator;
        [SerializeField] private Transform sageCharacter;
        [SerializeField] private Animator sageAnimator;
        [SerializeField] private Transform playerVespaRoot;
        [SerializeField] private Transform vrRiderOrigin;
        [SerializeField] private Transform ovrCameraRigRoot;
        [SerializeField] private Transform vrCamera;

        [Header("Finish Stage Anchors (Near RACE_FINISH_Gate)")]
        [SerializeField] private GameObject victoryPodiumRoot;
        [SerializeField] private GameObject victorySageRock;
        [SerializeField] private Transform finishStageAnchor;
        [SerializeField] private Transform finStageSlot;
        [SerializeField] private Transform sageStageSlot;
        [SerializeField] private Transform finishCameraAnchor;
        [SerializeField] private Transform finishRewardCardAnchor;
        [SerializeField] private float sageRockSeatOffsetY = -0.04f;

        [Header("UI References")]
        [SerializeField] private WristTimerUI wristTimerUI;
        [SerializeField] private RewardSummaryCardUI rewardSummaryCard;
        [SerializeField] private LazyFollowSubtitleUI subtitleBar;

        [Header("VR Comfort & Staging Settings")]
        [SerializeField] private float minSafeCameraDistance = 2.5f;
        [SerializeField] private float vespaSlowEnoughSpeed = 0.8f;
        [SerializeField] private float maxWaitForVespaStop = 2.6f;
        [SerializeField] private float cameraMoveDuration = 0.65f;
        [SerializeField] private string sageCelebratePrimaryState = "Sage_Cheer_Track1";
        [SerializeField] private string sageCelebrateFallbackState = "Sage_Celebrate";
        [SerializeField] private string finCelebratePrimaryState = "Fin_Victory_Raise";
        [SerializeField] private string finCelebrateFallbackState = "Fin_Idle_Stand";

        [Header("Phase Timings (Seconds)")]
        [SerializeField] private float phase2StageStartTime = 1.5f;
        [SerializeField] private float phase3HonoringStartTime = 3.2f;
        [SerializeField] private float phase4CardRevealTime = 4.5f;

        [Header("Quest 3 Reward Particle VFX (Max 40 Particles)")]
        [SerializeField] private Material rewardParticleMaterial;
        [SerializeField] private int maxRewardParticles = 40;

        private Vector3 _sageOriginalPos;
        private Quaternion _sageOriginalRot;
        private Vector3 _sageOriginalScale = Vector3.one;
        private bool _sageOriginalActive = true;
        private bool _hasCachedSagePose;

        private Vector3 _finOriginalPos;
        private Quaternion _finOriginalRot;
        private Vector3 _finOriginalScale = Vector3.one;
        private bool _hasCachedFinPose;

        private Transform _rigOriginalParent;
        private Vector3 _rigOriginalLocalPos;
        private Quaternion _rigOriginalLocalRot;
        private bool _hasCachedRigPose;

        private Coroutine _ceremonyCoroutine;
        private Coroutine _celebrateBobCoroutine;
        private Coroutine _hapticCoroutine;
        private ParticleSystem _rewardParticles;
        private Rigidbody _playerVespaRb;
        private bool _ceremonyActive;

        private void Awake()
        {
            CacheOriginalPoses();
            if (playerVespaRoot != null)
                _playerVespaRb = playerVespaRoot.GetComponent<Rigidbody>();

            // Keep Fin, VictoryPodium & Victory_SageRock hidden during active racing so track & Vespa stay clean
            if (finCharacter != null)
                finCharacter.gameObject.SetActive(false);
            if (victoryPodiumRoot != null)
                victoryPodiumRoot.SetActive(false);
            if (victorySageRock != null)
                victorySageRock.SetActive(false);
        }

        private void CacheOriginalPoses()
        {
            if (sageCharacter != null && !_hasCachedSagePose)
            {
                _sageOriginalPos = sageCharacter.position;
                _sageOriginalRot = sageCharacter.rotation;
                _sageOriginalScale = sageCharacter.localScale;
                _sageOriginalActive = sageCharacter.gameObject.activeSelf;
                _hasCachedSagePose = true;
            }

            if (finCharacter != null && !_hasCachedFinPose)
            {
                _finOriginalPos = finCharacter.position;
                _finOriginalRot = finCharacter.rotation;
                _finOriginalScale = finCharacter.localScale;
                _hasCachedFinPose = true;
            }

            if (ovrCameraRigRoot != null && !_hasCachedRigPose)
            {
                _rigOriginalParent = ovrCameraRigRoot.parent;
                _rigOriginalLocalPos = ovrCameraRigRoot.localPosition;
                _rigOriginalLocalRot = ovrCameraRigRoot.localRotation;
                _hasCachedRigPose = true;
            }
        }

        /// <summary>
        /// Runs the full 4-phase Track 1 Victory & Honoring Ceremony on FinishStage_Anchor.
        /// </summary>
        public void PlayVictoryCeremony(
            float elapsedRaceTime,
            float remainingTime,
            int playerPosition,
            int totalRacers,
            float upgradedLimitSeconds = 180f,
            AudioClip overrideVictoryFanfare = null,
            AudioClip overrideSagePraiseVO = null)
        {
            ResetCeremony(restoreImmediate: false);
            CacheOriginalPoses();

            if (vrCamera == null && Camera.main != null)
                vrCamera = Camera.main.transform;

            _ceremonyCoroutine = StartCoroutine(VictoryCeremonyRoutine(
                elapsedRaceTime,
                remainingTime,
                playerPosition,
                totalRacers,
                upgradedLimitSeconds,
                overrideVictoryFanfare,
                overrideSagePraiseVO));
        }

        /// <summary>
        /// Stops all ceremony coroutines/particles/haptics, re-attaches OVRCameraRig back to VR_RiderOrigin,
        /// hides Fin during racing, resets Sage, and hides UI_004_RewardSummaryCard.
        /// </summary>
        public void ResetCeremony(bool restoreImmediate = true)
        {
            _ceremonyActive = false;

            if (_ceremonyCoroutine != null)
            {
                StopCoroutine(_ceremonyCoroutine);
                _ceremonyCoroutine = null;
            }
            if (_celebrateBobCoroutine != null)
            {
                StopCoroutine(_celebrateBobCoroutine);
                _celebrateBobCoroutine = null;
            }
            if (_hapticCoroutine != null)
            {
                StopCoroutine(_hapticCoroutine);
                _hapticCoroutine = null;
            }

            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);

            if (_rewardParticles != null)
            {
                _rewardParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (restoreImmediate)
            {
                if (victoryPodiumRoot != null)
                    victoryPodiumRoot.SetActive(false);
                if (victorySageRock != null)
                    victorySageRock.SetActive(false);

                // Restore OVRCameraRig back onto Player Vespa (VR_RiderOrigin)
                if (ovrCameraRigRoot != null && _hasCachedRigPose)
                {
                    Transform targetParent = _rigOriginalParent != null ? _rigOriginalParent : playerVespaRoot;
                    ovrCameraRigRoot.SetParent(targetParent, false);
                    if (vrRiderOrigin != null && targetParent == playerVespaRoot)
                    {
                        ovrCameraRigRoot.localPosition = _rigOriginalLocalPos;
                        ovrCameraRigRoot.localRotation = _rigOriginalLocalRot;
                    }
                    else
                    {
                        ovrCameraRigRoot.localPosition = _rigOriginalLocalPos;
                        ovrCameraRigRoot.localRotation = _rigOriginalLocalRot;
                    }
                }

                // Hide Fin during active racing
                if (finCharacter != null)
                {
                    if (_hasCachedFinPose)
                    {
                        finCharacter.SetPositionAndRotation(_finOriginalPos, _finOriginalRot);
                        finCharacter.localScale = _finOriginalScale;
                    }
                    finCharacter.gameObject.SetActive(false);
                }

                // Restore Sage to original start-of-race pose
                if (sageCharacter != null && _hasCachedSagePose)
                {
                    sageCharacter.SetPositionAndRotation(_sageOriginalPos, _sageOriginalRot);
                    sageCharacter.localScale = _sageOriginalScale;
                    sageCharacter.gameObject.SetActive(_sageOriginalActive);
                }
            }

            if (rewardSummaryCard != null)
            {
                rewardSummaryCard.Hide();
            }
        }

        private IEnumerator VictoryCeremonyRoutine(
            float elapsedRaceTime,
            float remainingTime,
            int playerPosition,
            int totalRacers,
            float upgradedLimitSeconds,
            AudioClip overrideVictoryFanfare,
            AudioClip overrideSagePraiseVO)
        {
            Track1AudioManager audio = Track1AudioManager.Instance;
            _ceremonyActive = true;

            // =================================================================
            // PHASE 1 (0.0s - 1.5s+): Finish SFX & Wait for Vespa Smooth Auto-Brake
            // =================================================================
            if (audio != null)
            {
                audio.PlayOneShot2D(audio.finishLine);
                AudioClip fanfare = overrideVictoryFanfare != null ? overrideVictoryFanfare : audio.raceVictory;
                audio.PlayOneShot2D(fanfare);
            }

            float waitElapsed = 0f;
            if (_playerVespaRb == null && playerVespaRoot != null)
                _playerVespaRb = playerVespaRoot.GetComponent<Rigidbody>();

            while (waitElapsed < phase2StageStartTime ||
                   (waitElapsed < maxWaitForVespaStop && _playerVespaRb != null && GetHorizontalSpeed(_playerVespaRb) > vespaSlowEnoughSpeed))
            {
                waitElapsed += Time.deltaTime;
                yield return null;
            }

            // =================================================================
            // PHASE 2: Reveal VictoryPodium & Victory_SageRock, Stage Fin & Sage
            // =================================================================
            if (victoryPodiumRoot != null)
                victoryPodiumRoot.SetActive(true);
            if (victorySageRock != null)
                victorySageRock.SetActive(true);

            Vector3 finPos = StageCharacterAtSlot(finCharacter, finStageSlot, defaultLocalOffset: new Vector3(0f, 0.85f, 0f), defaultLocalYaw: 180f, useBoundsFootOffset: true, extraOffsetY: 0f);
            Vector3 sagePos = StageCharacterAtSlot(sageCharacter, sageStageSlot, defaultLocalOffset: new Vector3(1.85f, 0.38f, -0.75f), defaultLocalYaw: 205f, useBoundsFootOffset: false, extraOffsetY: sageRockSeatOffsetY);

            // Disable VR-hand-to-Vespa IK binder on Fin during the staged cutscene so his arms stay natural
            if (finCharacter != null)
            {
                PlayerCharacterVRHandsBinder handsBinder = finCharacter.GetComponent<PlayerCharacterVRHandsBinder>();
                if (handsBinder != null) handsBinder.enabled = false;
            }

            bool sageAnimPlayed = TryPlayAnimatorState(sageAnimator, sageCelebratePrimaryState, sageCelebrateFallbackState);
            bool finAnimPlayed = TryPlayAnimatorState(finAnimator, finCelebratePrimaryState, finCelebrateFallbackState);

            // Comfortably detach and move root OVRCameraRig to FinishCamera_Anchor
            // (CenterEyeAnchor local head tracking remains 100% untouched!)
            if (ovrCameraRigRoot != null && finishCameraAnchor != null)
            {
                yield return StartCoroutine(SmoothMoveRigToAnchor(ovrCameraRigRoot, finishCameraAnchor, cameraMoveDuration));
            }

            if (!sageAnimPlayed || !finAnimPlayed)
            {
                _celebrateBobCoroutine = StartCoroutine(ProceduralStageCelebrateRoutine(
                    finPos, !finAnimPlayed,
                    sagePos, !sageAnimPlayed));
            }

            // Play Sage VO-18 & subtitle
            if (audio != null)
            {
                AudioClip praiseVO = overrideSagePraiseVO != null ? overrideSagePraiseVO : audio.voRaceWin;
                audio.PlaySageVO(praiseVO);
            }
            subtitleBar?.ShowSubtitle("Sage", "Wonderful, Fin! You conquered the beach track — you've earned +180s of surface time!", 4.2f);

            float waitToPhase3 = Mathf.Max(0.25f, phase3HonoringStartTime - phase2StageStartTime - cameraMoveDuration);
            yield return new WaitForSeconds(waitToPhase3);

            // =================================================================
            // PHASE 3: Oceanic Reward Particle Stream (Sage -> Fin / Wrist Timer)
            // =================================================================
            float phase3Duration = Mathf.Max(0.6f, phase4CardRevealTime - phase3HonoringStartTime);
            Vector3 streamStart = sageCharacter != null ? sageCharacter.position + Vector3.up * 0.85f : sagePos + Vector3.up * 0.85f;
            Vector3 finChestTarget = finCharacter != null ? finCharacter.position + Vector3.up * 0.95f : finPos + Vector3.up * 0.95f;

            EnsureRewardParticleSystem();
            if (_rewardParticles != null)
            {
                _rewardParticles.transform.position = streamStart;
                _rewardParticles.Clear();
                _rewardParticles.Play();
            }

            float travelDuration = phase3Duration * 0.72f;
            float elapsed = 0f;
            while (elapsed < travelDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, travelDuration));
                float eased = t * t * (3f - 2f * t);

                Vector3 midPoint = Vector3.Lerp(streamStart, finChestTarget, 0.5f) + Vector3.up * 0.5f;
                Vector3 pos = QuadraticBezier(streamStart, midPoint, finChestTarget, eased);
                if (_rewardParticles != null) _rewardParticles.transform.position = pos;
                yield return null;
            }

            if (audio != null)
            {
                audio.PlayOneShot2D(audio.rewardTimeUp);
            }

            if (_rewardParticles != null)
            {
                _rewardParticles.Emit(18);
                _rewardParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            _hapticCoroutine = StartCoroutine(PlayCelebratoryHapticsRoutine());
            wristTimerUI?.PlayTimeUpgradeAnimation(upgradedLimitSeconds, 1.2f);

            float remainingPhase3 = Mathf.Max(0.05f, phase3Duration - travelDuration);
            yield return new WaitForSeconds(remainingPhase3);

            // =================================================================
            // PHASE 4: Reveal UI_004_RewardSummaryCard Framed Beside/Above Fin & Sage
            // =================================================================
            audio?.PlayVictoryMusic();

            if (rewardSummaryCard != null)
            {
                rewardSummaryCard.ShowVictory(elapsedRaceTime, vrCamera);

                if (finishRewardCardAnchor != null)
                {
                    rewardSummaryCard.transform.SetPositionAndRotation(
                        finishRewardCardAnchor.position,
                        finishRewardCardAnchor.rotation);
                }
                else if (finishCameraAnchor != null)
                {
                    Vector3 fwd = Vector3.ProjectOnPlane(finishCameraAnchor.forward, Vector3.up).normalized;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    rewardSummaryCard.transform.position = finishCameraAnchor.position + fwd * 1.95f + Vector3.up * 0.45f;
                    rewardSummaryCard.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                }

                TextMeshProUGUI timeLbl = rewardSummaryCard.transform.Find("FinalTime_Text")?.GetComponent<TextMeshProUGUI>();
                if (timeLbl != null)
                {
                    timeLbl.text = $"{FormatOrdinal(playerPosition)}/{totalRacers}  |  {FormatTime(elapsedRaceTime)}  |  +{Mathf.CeilToInt(remainingTime)}s Left";
                }
                TextMeshProUGUI badgeLbl = rewardSummaryCard.transform.Find("RewardBadge_BG/RewardBadge_Text")?.GetComponent<TextMeshProUGUI>();
                if (badgeLbl != null)
                {
                    badgeLbl.text = $"Human Time Upgraded: 90s -> {Mathf.RoundToInt(upgradedLimitSeconds)}s";
                }

                yield return StartCoroutine(SmoothScaleInCard(rewardSummaryCard.transform, 0.35f));
            }

            _ceremonyCoroutine = null;
        }

        // =====================================================================
        // CHARACTER STAGING & VR CAMERA RIG TRANSITION HELPERS
        // =====================================================================

        private Vector3 StageCharacterAtSlot(
            Transform character,
            Transform slot,
            Vector3 defaultLocalOffset,
            float defaultLocalYaw,
            bool useBoundsFootOffset = true,
            float extraOffsetY = 0f)
        {
            if (character == null) return Vector3.zero;

            character.gameObject.SetActive(true);
            Vector3 targetPos;
            Quaternion targetRot;

            if (slot != null)
            {
                targetPos = slot.position;
                targetRot = slot.rotation;
            }
            else if (finishStageAnchor != null)
            {
                targetPos = finishStageAnchor.TransformPoint(defaultLocalOffset);
                targetRot = finishStageAnchor.rotation * Quaternion.Euler(0f, defaultLocalYaw, 0f);
            }
            else
            {
                targetPos = character.position;
                targetRot = character.rotation;
            }

            // Place character and align feet/plastron flush with surface
            character.SetPositionAndRotation(targetPos, targetRot);
            float footOffset = useBoundsFootOffset ? ComputeFootOffsetFromPivot(character) : 0f;
            Vector3 groundedPos = new Vector3(targetPos.x, targetPos.y - footOffset + extraOffsetY, targetPos.z);
            character.position = groundedPos;
            return groundedPos;
        }

        private static float ComputeFootOffsetFromPivot(Transform character)
        {
            Renderer[] renderers = character.GetComponentsInChildren<Renderer>(true);
            float minY = float.MaxValue;
            bool found = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 0.00001f) continue;
                if (b.min.y < minY)
                {
                    minY = b.min.y;
                    found = true;
                }
            }

            if (!found) return 0f;
            float offset = minY - character.position.y;
            // Clamp to reasonable range so any stray outlier mesh never launches the character
            return Mathf.Clamp(offset, -1.5f, 1.5f);
        }

        private IEnumerator SmoothMoveRigToAnchor(Transform rigRoot, Transform targetAnchor, float duration)
        {
            // Detach from Vespa so Vespa suspension/physics never jostles the viewing rig
            rigRoot.SetParent(null, true);

            Vector3 startPos = rigRoot.position;
            Quaternion startRot = rigRoot.rotation;
            Vector3 endPos = targetAnchor.position;

            // Keep rig strictly upright (Y-axis yaw only) so VR horizon stays level & comfortable
            Vector3 flatFwd = Vector3.ProjectOnPlane(targetAnchor.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            Quaternion endRot = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);

            // Safety check: keep at least minSafeCameraDistance from FinishStage_Anchor center
            if (finishStageAnchor != null)
            {
                Vector3 toCam = new Vector3(endPos.x - finishStageAnchor.position.x, 0f, endPos.z - finishStageAnchor.position.z);
                if (toCam.magnitude < minSafeCameraDistance && toCam.sqrMagnitude > 0.0001f)
                {
                    Vector3 pushed = finishStageAnchor.position + toCam.normalized * minSafeCameraDistance;
                    endPos = new Vector3(pushed.x, endPos.y, pushed.z);
                }
            }

            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = t * t * (3f - 2f * t);
                rigRoot.SetPositionAndRotation(
                    Vector3.Lerp(startPos, endPos, eased),
                    Quaternion.Slerp(startRot, endRot, eased));
                yield return null;
            }

            rigRoot.SetPositionAndRotation(endPos, endRot);
        }

        private static bool TryPlayAnimatorState(Animator anim, string primaryState, string fallbackState)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return false;

            if (!string.IsNullOrEmpty(primaryState) && anim.HasState(0, Animator.StringToHash(primaryState)))
            {
                anim.Play(primaryState, 0, 0f);
                return true;
            }
            if (!string.IsNullOrEmpty(fallbackState) && anim.HasState(0, Animator.StringToHash(fallbackState)))
            {
                anim.Play(fallbackState, 0, 0f);
                return true;
            }
            return false;
        }

        private IEnumerator ProceduralStageCelebrateRoutine(
            Vector3 finBasePos, bool animateFin,
            Vector3 sageBasePos, bool animateSage)
        {
            float t = 0f;
            while (_ceremonyActive)
            {
                t += Time.deltaTime;

                if (animateSage && sageCharacter != null)
                {
                    float hop = Mathf.Abs(Mathf.Sin(t * 4.0f)) * 0.08f;
                    float squash = 1f + Mathf.Sin(t * 8.0f) * 0.025f;
                    sageCharacter.position = sageBasePos + Vector3.up * hop;
                    sageCharacter.localScale = new Vector3(
                        _sageOriginalScale.x * (2f - squash),
                        _sageOriginalScale.y * squash,
                        _sageOriginalScale.z * (2f - squash));
                }

                if (animateFin && finCharacter != null)
                {
                    float hop = Mathf.Abs(Mathf.Sin((t + 0.35f) * 4.4f)) * 0.09f;
                    float squash = 1f + Mathf.Sin((t + 0.35f) * 8.8f) * 0.025f;
                    finCharacter.position = finBasePos + Vector3.up * hop;
                    finCharacter.localScale = new Vector3(
                        _finOriginalScale.x * (2f - squash),
                        _finOriginalScale.y * squash,
                        _finOriginalScale.z * (2f - squash));
                }

                yield return null;
            }
        }

        // =====================================================================
        // QUEST 3 URP OCEANIC REWARD PARTICLE SYSTEM (MAX 40 PARTICLES)
        // =====================================================================

        private void EnsureRewardParticleSystem()
        {
            if (_rewardParticles != null) return;

            GameObject vfxGo = new GameObject("VFX_OceanicRewardStream");
            vfxGo.transform.SetParent(transform, false);

            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.maxParticles = Mathf.Clamp(maxRewardParticles, 10, 40);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(ColorOceanCyan, ColorOceanCoral);

            var emission = ps.emission;
            emission.rateOverTime = 28f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.10f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(ColorOceanCyan, 0f), new GradientColorKey(ColorOceanCoral, 0.55f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.3f, 1.0f),
                new Keyframe(1f, 0.0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer psr = vfxGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;

            if (rewardParticleMaterial != null)
            {
                psr.sharedMaterial = rewardParticleMaterial;
            }
            else
            {
                Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (urpParticleShader == null) urpParticleShader = Shader.Find("Particles/Standard Unlit");
                Material fallbackMat = new Material(urpParticleShader);
                fallbackMat.SetColor("_BaseColor", Color.white);
                psr.sharedMaterial = fallbackMat;
            }

            _rewardParticles = ps;
        }

        private IEnumerator PlayCelebratoryHapticsRoutine()
        {
            var devices = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devices);
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                {
                    devices[i].SendHapticImpulse(0u, 0.45f, 0.28f);
                }
            }

            OVRInput.SetControllerVibration(0.35f, 0.45f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0.35f, 0.45f, OVRInput.Controller.RTouch);
            yield return new WaitForSeconds(0.28f);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            _hapticCoroutine = null;
        }

        private static IEnumerator SmoothScaleInCard(Transform card, float duration)
        {
            if (card == null) yield break;
            Vector3 finalScale = card.localScale;
            Vector3 startScale = finalScale * 0.82f;
            card.localScale = startScale;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                card.localScale = Vector3.Lerp(startScale, finalScale, eased);
                yield return null;
            }
            card.localScale = finalScale;
        }

        private static float GetHorizontalSpeed(Rigidbody rb)
        {
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        private static Vector3 QuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
        }

        private static string FormatTime(float sec)
        {
            int mins = Mathf.FloorToInt(sec / 60f);
            float rem = Mathf.Max(0f, sec - mins * 60f);
            return $"{mins:00}:{rem:00.0}";
        }

        private static string FormatOrdinal(int n)
        {
            if (n == 1) return "1st";
            if (n == 2) return "2nd";
            if (n == 3) return "3rd";
            return $"{n}th";
        }

        public void SetVictoryPodium(GameObject podiumRoot, Transform slot1)
        {
            victoryPodiumRoot = podiumRoot;
            if (slot1 != null) finStageSlot = slot1;
        }

        public void SetVictorySageRock(GameObject sageRock, Transform sageSlot)
        {
            victorySageRock = sageRock;
            if (sageSlot != null) sageStageSlot = sageSlot;
        }

        public void ConfigureStageReferences(
            Transform fin,
            Animator finAnim,
            Transform sage,
            Animator sageAnim,
            Transform vespaRoot,
            Transform riderOrigin,
            Transform rigRoot,
            Transform cam,
            Transform stageAnchor,
            Transform finSlot,
            Transform sageSlot,
            Transform camAnchor,
            Transform cardAnchor,
            WristTimerUI wrist,
            RewardSummaryCardUI card,
            LazyFollowSubtitleUI subtitle,
            Material particleMat)
        {
            finCharacter = fin;
            finAnimator = finAnim;
            sageCharacter = sage;
            sageAnimator = sageAnim;
            playerVespaRoot = vespaRoot;
            vrRiderOrigin = riderOrigin;
            ovrCameraRigRoot = rigRoot;
            vrCamera = cam;
            finishStageAnchor = stageAnchor;
            finStageSlot = finSlot;
            sageStageSlot = sageSlot;
            finishCameraAnchor = camAnchor;
            finishRewardCardAnchor = cardAnchor;
            wristTimerUI = wrist;
            rewardSummaryCard = card;
            subtitleBar = subtitle;
            rewardParticleMaterial = particleMat;
        }
    }
}

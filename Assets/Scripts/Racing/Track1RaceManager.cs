using System.Collections;
using System.Collections.Generic;
using OceanRacer.Audio;
using OceanRacer.UI.Track1;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace OceanRacer.Racing
{
    public enum Track1RaceState
    {
        PreRace_Countdown,
        Racing,
        RaceWon,
        RaceLost_RivalWon,
        RaceLost_TimesUp
    }

    /// <summary>
    /// Win / Loss Race State Machine for "Ocean Racer — Level 1: Beach Beginner Race Track".
    /// Wires directly to the existing Track 1 UI prefabs (Countdown Sign, Vespa Dash Race HUD,
    /// Wrist Human Timer, Reward/Summary Card, Subtitle Bar), Track1AudioManager, and TrackCheckpoints.
    /// All external references are null-safe.
    /// </summary>
    [DisallowMultipleComponent]
    public class Track1RaceManager : MonoBehaviour
    {
        public static Track1RaceManager Instance { get; private set; }
        public const string UnlockedTimeLimitPrefsKey = "OceanRacer_UnlockedSurfaceTimeLimit";
        public static float UnlockedSurfaceTimeLimit => PlayerPrefs.GetFloat(UnlockedTimeLimitPrefsKey, 90f);

        private static readonly Color CyanFlashColor = new Color(0.000f, 0.706f, 0.847f, 1f); // #00B4D8
        private static readonly Color WarningRedColor = new Color(0.898f, 0.282f, 0.302f, 1f); // #E5484D

        [Header("Race Configuration")]
        [SerializeField] private float countdownDuration = 4.0f;
        [SerializeField] private float humanFormTimeLimit = 90.0f;
        [SerializeField] private float victoryUnlockedTimeLimit = 180.0f;
        [SerializeField] private float winBrakeDuration = 2.5f;
        [SerializeField] private bool autoStartOnPlay = true;

        [Header("Player & Scene References")]
        [SerializeField] private Transform playerVespaRoot;
        [SerializeField] private Rigidbody playerVespaRigidbody;
        [SerializeField] private MonoBehaviour[] playerMovementScriptsToLock;
        [SerializeField] private Transform vrCamera;
        [SerializeField] private Transform[] aiOpponents;
        [SerializeField] private VesbaAIBoat[] aiVesbaBoats;
        [SerializeField] private Animator sageAnimator;
        [SerializeField] private AudioSource sageAudioSource;
        [SerializeField] private string sageCelebrateState = "Sage_Cheer_Track1";
        [SerializeField] private Track1VictoryCeremony victoryCeremony;

        [Header("Sequential Checkpoints & Finish")]
        [SerializeField] private TrackCheckpoint[] checkpoints;
        [SerializeField] private TrackCheckpoint finishLine;

        [Header("Existing Track 1 UI References")]
        [SerializeField] private GameObject countdownSignRoot;
        [SerializeField] private TextMeshProUGUI countdownText;
        [SerializeField] private RaceDashHUD vespaDashHUD;
        [SerializeField] private TextMeshProUGUI dashCheckpointFlashText;
        [SerializeField] private TextMeshProUGUI dashPositionText;
        [SerializeField] private WristTimerUI wristTimerUI;
        [SerializeField] private WaterVignetteOverlay waterVignetteOverlay;
        [SerializeField] private RewardSummaryCardUI rewardSummaryCard;
        [SerializeField] private RewardSummaryCardUI timesUpRestartCard; // Optional separate card; falls back to rewardSummaryCard
        [SerializeField] private LazyFollowSubtitleUI subtitleBar;

        [Header("Race Audio Clips (Sage VO & SFX)")]
        [Tooltip("Subtle warning chime played once at 30 seconds remaining.")]
        [SerializeField] private AudioClip warning30sSFX;
        [Tooltip("Soft heartbeat + underwater bubble SFX played at 10 seconds remaining.")]
        [SerializeField] private AudioClip heartbeatAndBubbles10sSFX;
        [Tooltip("Sage's urgent 10s voice line: 'Fin, hurry back to the water!'")]
        [SerializeField] private AudioClip sageHurryWarningClip;
        [Tooltip("Sage's congratulatory praise voice line played on Victory.")]
        [SerializeField] private AudioClip sageVictoryPraiseClip;
        [Tooltip("Sage's encouraging voice line played on Defeat / Timeout.")]
        [SerializeField] private AudioClip sageLoseEncourageClip;
        [Tooltip("Victory fanfare SFX played when player wins.")]
        [SerializeField] private AudioClip victoryFanfareSFX;
        [Tooltip("Defeat / timeout splash SFX played when player loses.")]
        [SerializeField] private AudioClip loseRaceSFX;

        [Header("Continue / Scene Transition")]
        [SerializeField] private string caveSceneName = "CaveWorkshop";
        public UnityEvent OnContinueToCave;
        public UnityEvent OnRaceWon;
        public UnityEvent OnRaceLost;
        public UnityEvent OnRaceRestarted;

        public Track1RaceState CurrentState { get; private set; } = Track1RaceState.PreRace_Countdown;
        public bool isRaceOver { get; private set; }
        public float RaceTimeLimit => humanFormTimeLimit;
        public float RemainingHumanTime => _remainingTime;
        public float ElapsedRaceTime => _raceElapsedTime;

        private Vector3 _startGridPos;
        private Quaternion _startGridRot;
        private bool _hasStartGridPose;

        private int _nextCheckpointIndex;
        private float _remainingTime;
        private float _raceElapsedTime;
        private bool _triggered30sWarn;
        private bool _triggered10sWarn;

        private Coroutine _stateCoroutine;
        private Coroutine _cpFlashCoroutine;
        private Color _cpOriginalColor = Color.white;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (playerVespaRoot != null)
            {
                _startGridPos = playerVespaRoot.position;
                _startGridRot = playerVespaRoot.rotation;
                _hasStartGridPose = true;
                if (playerVespaRigidbody == null)
                    playerVespaRigidbody = playerVespaRoot.GetComponent<Rigidbody>();
            }

            if (dashCheckpointFlashText != null)
                _cpOriginalColor = dashCheckpointFlashText.color;

            WireUIButtons();
        }

        private void Start()
        {
            if (vrCamera == null && Camera.main != null)
                vrCamera = Camera.main.transform;

            SubscribeAIBoats();

            if (autoStartOnPlay)
            {
                StartRaceSequence();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeAIBoats();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
            // Quick Editor testing shortcuts: C = Pass Next Checkpoint, K = Force Win, L = Force Time's Up, R = Force Rival Win
            if (Input.GetKeyDown(KeyCode.C)) DebugPassNextCheckpoint();
            if (Input.GetKeyDown(KeyCode.K)) ForceWin();
            if (Input.GetKeyDown(KeyCode.L)) ForceTimesUp();
            if (Input.GetKeyDown(KeyCode.R)) ForceRivalDefeat();
#endif

            if (isRaceOver || CurrentState != Track1RaceState.Racing) return;

#if ENABLE_INPUT_SYSTEM
            // Debug shortcut: press 'T' during an active race to jump remainingTime to 31s for rapid warning/timeout testing
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                _remainingTime = 31f;
                _triggered30sWarn = false;
                _triggered10sWarn = false;
                vespaDashHUD?.SetTimerWarningState(false, false);
                waterVignetteOverlay?.HideImmediate();
                Track1AudioManager.Instance?.StopLowTimeHeartbeat();
                UpdateLiveHUD();
                Debug.Log("[Track1RaceManager] Debug 'T' pressed: remainingTime set to 31.0s.");
            }
#endif

            // Poll AI rival boats for hasFinishedRace so an AI win always blocks player victory
            if (CheckAnyAIRivalFinished(out VesbaAIBoat finishedRival))
            {
                NotifyRivalFinished(finishedRival);
                return;
            }

            _raceElapsedTime += Time.deltaTime;
            _remainingTime = Mathf.Max(0f, _remainingTime - Time.deltaTime);

            UpdateLiveHUD();
            UpdateTimerWarnings();

            if (_remainingTime <= 0f)
            {
                TriggerLossTimesUp();
            }
        }

        // =====================================================================
        // PUBLIC RACE FLOW CONTROL
        // =====================================================================

        public void StartRaceSequence()
        {
            if (_stateCoroutine != null) StopCoroutine(_stateCoroutine);

            isRaceOver = false;
            CurrentState = Track1RaceState.PreRace_Countdown;
            _nextCheckpointIndex = 0;
            _remainingTime = humanFormTimeLimit;
            _raceElapsedTime = 0f;
            _triggered30sWarn = false;
            _triggered10sWarn = false;

            // Hide modal summary/restart cards & reset any active victory ceremony during race
            victoryCeremony?.ResetCeremony();
            if (rewardSummaryCard != null) rewardSummaryCard.Hide();
            if (timesUpRestartCard != null) timesUpRestartCard.Hide();

            // Reset wrist timer, water vignette & dash HUD (displays 01:30.0 until GO!)
            wristTimerUI?.ResetTimer(humanFormTimeLimit);
            waterVignetteOverlay?.HideImmediate();
            vespaDashHUD?.SetTimerWarningState(false, false);
            vespaDashHUD?.UpdateLap(1, 1);
            vespaDashHUD?.UpdateCheckpoint(0, checkpoints != null ? checkpoints.Length : 3);
            vespaDashHUD?.UpdateRaceTime(humanFormTimeLimit);
            vespaDashHUD?.UpdateSpeed(0f);

            // Clear checkpoint highlights & keep all AI Vespas stationary until GO!
            SetAllCheckpointHighlightsOff();
            StopAllAIBoats();
            Track1AudioManager.Instance?.StopLowTimeHeartbeat();

            _stateCoroutine = StartCoroutine(CountdownRoutine());
        }

        public void RetryRace()
        {
            if (_stateCoroutine != null) StopCoroutine(_stateCoroutine);
            victoryCeremony?.ResetCeremony();
            Track1AudioManager.Instance?.StopMusic();
            Track1AudioManager.Instance?.StopLowTimeHeartbeat();

            // Reset Player Vespa cleanly back to Start Grid
            if (playerVespaRoot != null && _hasStartGridPose)
            {
                if (playerVespaRigidbody != null)
                {
                    playerVespaRigidbody.linearVelocity = Vector3.zero;
                    playerVespaRigidbody.angularVelocity = Vector3.zero;
                }
                playerVespaRoot.SetPositionAndRotation(_startGridPos, _startGridRot);
            }

            // Reset AI Vespas back to their start positions before restarting countdown
            ResetAllAIBoats();

            OnRaceRestarted?.Invoke();
            StartRaceSequence();
        }

        public void ContinueToCave()
        {
            OnContinueToCave?.Invoke();
            if (!string.IsNullOrEmpty(caveSceneName) && Application.CanStreamedLevelBeLoaded(caveSceneName))
            {
                SceneManager.LoadScene(caveSceneName);
            }
            else
            {
                Debug.Log($"[Track1RaceManager] Continue clicked — scene '{caveSceneName}' is not in Build Settings yet; staying safely in Track 1.");
            }
        }

        public bool IsPlayerCollider(Collider other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player")) return true;
            if (playerVespaRoot != null && (other.transform == playerVespaRoot || other.transform.IsChildOf(playerVespaRoot)))
                return true;
            return other.GetComponentInParent<VespaAudioController>() != null;
        }

        public void NotifyCheckpointTriggered(TrackCheckpoint cp)
        {
            if (isRaceOver || CurrentState != Track1RaceState.Racing || cp == null) return;

            int totalCps = checkpoints != null ? checkpoints.Length : 0;

            if (cp.isFinishLine)
            {
                // Anti-Skip & Mutual-Exclusion Rule: Finish Line wins ONLY while !isRaceOver, all checkpoints passed, and time > 0
                if (!isRaceOver && _nextCheckpointIndex >= totalCps && _remainingTime > 0f)
                {
                    TriggerWin();
                }
                return;
            }

            // Sequential check: only accept the next expected checkpoint
            if (cp.checkpointIndex == _nextCheckpointIndex)
            {
                cp.SetActiveHighlight(false);
                _nextCheckpointIndex++;

                // SFX-32 + HAP-16 + Cyan flash on Vespa Race HUD
                Track1AudioManager audio = Track1AudioManager.Instance;
                audio?.PlayOneShot3D(audio.checkpointPass, cp.transform.position);
                SendVRHaptic(0.35f, 0.12f);
                FlashCheckpointCyan();

                vespaDashHUD?.UpdateCheckpoint(_nextCheckpointIndex, totalCps);
                HighlightNextTarget();
            }
        }

        public void NotifyRivalFinished(VesbaAIBoat winningRival)
        {
            // Strict single-outcome guard: only trigger if race is still actively running
            if (isRaceOver || CurrentState != Track1RaceState.Racing) return;

            string rivalName = winningRival != null ? winningRival.gameObject.name : "An AI rival";
            TriggerLossRivalWon(rivalName);
        }

        // =====================================================================
        // EDITOR / DEBUG TESTING SHORTCUTS (C, K, L, R)
        // =====================================================================

        public void DebugPassNextCheckpoint()
        {
            if (CurrentState != Track1RaceState.Racing) return;
            int totalCps = checkpoints != null ? checkpoints.Length : 0;
            if (_nextCheckpointIndex < totalCps && checkpoints[_nextCheckpointIndex] != null)
            {
                NotifyCheckpointTriggered(checkpoints[_nextCheckpointIndex]);
            }
            else if (finishLine != null)
            {
                NotifyCheckpointTriggered(finishLine);
            }
        }

        public void ForceWin()
        {
            if (CurrentState != Track1RaceState.Racing && CurrentState != Track1RaceState.PreRace_Countdown) return;
            _nextCheckpointIndex = checkpoints != null ? checkpoints.Length : 3;
            if (_remainingTime <= 0f) _remainingTime = 25f;
            TriggerWin();
        }

        public void ForceTimesUp()
        {
            if (CurrentState != Track1RaceState.Racing && CurrentState != Track1RaceState.PreRace_Countdown) return;
            _remainingTime = 0f;
            TriggerLossTimesUp();
        }

        public void ForceRivalDefeat()
        {
            if (CurrentState != Track1RaceState.Racing && CurrentState != Track1RaceState.PreRace_Countdown) return;
            TriggerLossRivalWon("Vesba_AI_1");
        }

        // =====================================================================
        // STATE MACHINE COROUTINES (COUNTDOWN, WIN, LOSS)
        // =====================================================================

        private IEnumerator CountdownRoutine()
        {
            SetPlayerInputLocked(true);

            if (countdownSignRoot != null) countdownSignRoot.SetActive(true);

            Track1AudioManager audio = Track1AudioManager.Instance;
            if (audio != null)
            {
                audio.PlaySageVO(audio.voPreRace);
            }
            subtitleBar?.ShowSubtitle("Sage", "Get ready, Fin! Follow the beach checkpoints!", 3.5f);

            // 3 -> 2 -> 1 -> GO! across 4.0 seconds (1.0s per step)
            string[] steps = { "3", "2", "1", "GO!" };
            float stepTime = countdownDuration / steps.Length;

            for (int i = 0; i < steps.Length; i++)
            {
                bool isGo = (i == steps.Length - 1);
                if (countdownText != null)
                {
                    countdownText.text = steps[i];
                    countdownText.color = isGo ? CyanFlashColor : Color.white;
                }

                // Frame-accurate 2D countdown audio synced with UI_CountdownSign
                if (isGo)
                {
                    Track1AudioManager.Instance?.PlayCountdownGo();

                    // Launch all AI Vespas & player at the exact moment "GO!" appears!
                    CurrentState = Track1RaceState.Racing;
                    SetPlayerInputLocked(false);
                    HighlightNextTarget();
                    StartAllAIBoats();
                    wristTimerUI?.StartTimer();
                    audio?.PlayRaceMusic();
                }
                else
                {
                    Track1AudioManager.Instance?.PlayCountdownTick();
                }

                yield return new WaitForSeconds(stepTime);
            }

            if (countdownSignRoot != null) countdownSignRoot.SetActive(false);
            _stateCoroutine = null;
        }

        private void TriggerWin()
        {
            if (isRaceOver || IsRaceEnded()) return;
            isRaceOver = true;
            CurrentState = Track1RaceState.RaceWon;
            if (_stateCoroutine != null) StopCoroutine(_stateCoroutine);

            wristTimerUI?.PauseTimer();
            waterVignetteOverlay?.SetWarningLevel(0f, false);
            vespaDashHUD?.SetTimerWarningState(false, false);
            SetAllCheckpointHighlightsOff();
            StopAllAIBoats();

            // Unlock and save the upgraded 180s surface time limit
            float upgradedLimit = Mathf.Max(UnlockedSurfaceTimeLimit, victoryUnlockedTimeLimit);
            PlayerPrefs.SetFloat(UnlockedTimeLimitPrefsKey, upgradedLimit);
            PlayerPrefs.Save();

            // Smooth VR-comfortable auto-brake over 2.5s (< 3 m/s^2 deceleration)
            SetPlayerInputLocked(true);
            _stateCoroutine = StartCoroutine(SmoothDecelerateVespa(winBrakeDuration));

            Track1AudioManager audio = Track1AudioManager.Instance;
            audio?.StopLowTimeHeartbeat();

            int pos = CalculatePlayerPosition(out int totalRacers);

            // Delegate celebratory sequence & delayed card reveal to Track1VictoryCeremony when present
            if (victoryCeremony != null)
            {
                victoryCeremony.PlayVictoryCeremony(
                    _raceElapsedTime,
                    _remainingTime,
                    pos,
                    totalRacers,
                    victoryUnlockedTimeLimit,
                    victoryFanfareSFX,
                    sageVictoryPraiseClip);
            }
            else
            {
                audio?.PlayOneShot2D(audio.finishLine);
                PlaySFX2D(victoryFanfareSFX, audio != null ? audio.raceVictory : null);
                PlaySageVoice(sageVictoryPraiseClip, audio != null ? audio.voRaceWin : null);
                audio?.PlayVictoryMusic();

                subtitleBar?.ShowSubtitle("Sage", "Wonderful, Fin! You've earned +180 seconds of surface time!", 4.0f);

                if (sageAnimator != null && !string.IsNullOrEmpty(sageCelebrateState))
                {
                    sageAnimator.Play(sageCelebrateState, 0, 0f);
                }

                if (rewardSummaryCard != null)
                {
                    rewardSummaryCard.ShowVictory(_raceElapsedTime, vrCamera);
                    PositionCardInFrontOfGaze(rewardSummaryCard.transform, 1.8f, 10f);

                    TextMeshProUGUI timeLbl = rewardSummaryCard.transform.Find("FinalTime_Text")?.GetComponent<TextMeshProUGUI>();
                    if (timeLbl != null)
                    {
                        timeLbl.text = $"{FormatOrdinal(pos)}/{totalRacers}  |  {FormatTime(_raceElapsedTime)}  |  +{Mathf.CeilToInt(_remainingTime)}s Left";
                    }
                    TextMeshProUGUI badgeLbl = rewardSummaryCard.transform.Find("RewardBadge_BG/RewardBadge_Text")?.GetComponent<TextMeshProUGUI>();
                    if (badgeLbl != null)
                    {
                        badgeLbl.text = $"Human Time Upgraded: 90s -> {Mathf.RoundToInt(victoryUnlockedTimeLimit)}s";
                    }
                }
            }

            OnRaceWon?.Invoke();
        }

        private void TriggerLossRivalWon(string rivalName)
        {
            if (isRaceOver || IsRaceEnded()) return;
            isRaceOver = true;
            CurrentState = Track1RaceState.RaceLost_RivalWon;
            if (_stateCoroutine != null) StopCoroutine(_stateCoroutine);

            wristTimerUI?.PauseTimer();
            waterVignetteOverlay?.SetWarningLevel(0f, false);
            vespaDashHUD?.SetTimerWarningState(false, false);
            SetAllCheckpointHighlightsOff();
            StopAllAIBoats();

            Track1AudioManager audio = Track1AudioManager.Instance;
            audio?.StopLowTimeHeartbeat();
            audio?.StopMusic();
            PlaySFX2D(loseRaceSFX, audio != null ? audio.timesUp : null);
            PlaySageVoice(sageLoseEncourageClip, audio != null ? audio.voRetry : null);

            subtitleBar?.ShowSubtitle("Sage", "No worries, Fin! A rival beat you to the line — give it another go!", 4.0f);

            // Immediately stop player Vespa controls and zero velocity so player cannot cross finish line after defeat
            SetPlayerInputLocked(true);
            StopPlayerVespaImmediate();

            // Show Defeat UI Panel 1.5m in front of gaze, 10 deg below eye line
            RewardSummaryCardUI lossCard = timesUpRestartCard != null ? timesUpRestartCard : rewardSummaryCard;
            if (lossCard != null)
            {
                lossCard.ShowRivalDefeat(rivalName, vrCamera);
                PositionCardInFrontOfGaze(lossCard.transform, 1.5f, 10f);
            }

            OnRaceLost?.Invoke();
        }

        private void TriggerLossTimesUp()
        {
            if (isRaceOver || IsRaceEnded()) return;
            isRaceOver = true;
            CurrentState = Track1RaceState.RaceLost_TimesUp;
            if (_stateCoroutine != null) StopCoroutine(_stateCoroutine);

            _remainingTime = 0f;
            wristTimerUI?.PauseTimer();
            wristTimerUI?.SetTimeRemaining(0f);
            vespaDashHUD?.UpdateRaceTime(0f);
            waterVignetteOverlay?.SetWarningLevel(0f, false);
            vespaDashHUD?.SetTimerWarningState(false, false);
            SetAllCheckpointHighlightsOff();
            StopAllAIBoats();

            Track1AudioManager audio = Track1AudioManager.Instance;
            audio?.StopLowTimeHeartbeat();
            audio?.StopMusic();
            PlaySFX2D(loseRaceSFX, audio != null ? audio.timesUp : null);
            PlaySageVoice(sageLoseEncourageClip, audio != null ? audio.voRetry : null);

            subtitleBar?.ShowSubtitle("Sage", "Time's up! Craft upgrades to race faster or try again!", 4.0f);

            // Immediately stop player Vespa controls and zero velocity so crossing finish after timeout is impossible
            SetPlayerInputLocked(true);
            StopPlayerVespaImmediate();

            // Show Time's Up Restart Card 1.5m in front of gaze, 10 deg below eye line
            RewardSummaryCardUI lossCard = timesUpRestartCard != null ? timesUpRestartCard : rewardSummaryCard;
            if (lossCard != null)
            {
                lossCard.ShowTimesUp(vrCamera);
                PositionCardInFrontOfGaze(lossCard.transform, 1.5f, 10f);
            }

            OnRaceLost?.Invoke();
        }

        private void StopPlayerVespaImmediate()
        {
            if (playerVespaRigidbody != null && !playerVespaRigidbody.isKinematic)
            {
                playerVespaRigidbody.linearVelocity = Vector3.zero;
                playerVespaRigidbody.angularVelocity = Vector3.zero;
            }
            if (playerVespaRoot != null)
            {
                var vespaCtrl = playerVespaRoot.GetComponent<OceanRacer.Vehicles.PlayerVespaController>();
                if (vespaCtrl != null) vespaCtrl.enabled = false;
            }
        }

        private bool CheckAnyAIRivalFinished(out VesbaAIBoat finishedRival)
        {
            EnsureAIBoatsCached();
            if (aiVesbaBoats != null)
            {
                for (int i = 0; i < aiVesbaBoats.Length; i++)
                {
                    if (aiVesbaBoats[i] != null && aiVesbaBoats[i].hasFinishedRace)
                    {
                        finishedRival = aiVesbaBoats[i];
                        return true;
                    }
                }
            }
            finishedRival = null;
            return false;
        }

        private bool IsRaceEnded()
        {
            return CurrentState == Track1RaceState.RaceWon
                || CurrentState == Track1RaceState.RaceLost_RivalWon
                || CurrentState == Track1RaceState.RaceLost_TimesUp;
        }

        private IEnumerator SmoothDecelerateVespa(float duration)
        {
            if (playerVespaRigidbody == null || duration <= 0.01f) yield break;

            Vector3 startVel = playerVespaRigidbody.linearVelocity;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (!playerVespaRigidbody.isKinematic)
                {
                    playerVespaRigidbody.linearVelocity = Vector3.Lerp(startVel, Vector3.zero, t);
                    playerVespaRigidbody.angularVelocity = Vector3.Lerp(playerVespaRigidbody.angularVelocity, Vector3.zero, t);
                }
                yield return new WaitForFixedUpdate();
            }

            if (!playerVespaRigidbody.isKinematic)
            {
                playerVespaRigidbody.linearVelocity = Vector3.zero;
                playerVespaRigidbody.angularVelocity = Vector3.zero;
            }
        }

        // =====================================================================
        // LIVE HUD, WRIST TIMER & HAPTICS
        // =====================================================================

        private void UpdateLiveHUD()
        {
            if (vespaDashHUD != null)
            {
                float speedKmh = playerVespaRigidbody != null ? playerVespaRigidbody.linearVelocity.magnitude * 3.6f : 0f;
                vespaDashHUD.UpdateSpeed(speedKmh);
                vespaDashHUD.UpdateRaceTime(_remainingTime);
            }

            if (dashPositionText != null)
            {
                int pos = CalculatePlayerPosition(out int total);
                dashPositionText.text = $"{FormatOrdinal(pos)} / {total}";
            }

            wristTimerUI?.SetTimeRemaining(_remainingTime);
        }

        private void UpdateTimerWarnings()
        {
            Track1AudioManager audio = Track1AudioManager.Instance;

            if (!_triggered30sWarn && _remainingTime <= 30f)
            {
                _triggered30sWarn = true;
                vespaDashHUD?.SetTimerWarningState(true, false);
                waterVignetteOverlay?.SetWarningLevel(0.55f, false);
                PlaySFX2D(warning30sSFX, audio != null ? audio.timer30sWarn : null);
                PlaySageVoice(null, audio != null ? audio.voTimer30s : null);
                subtitleBar?.ShowSubtitle("Sage", "30 seconds left! The sea is calling — pick up the pace, Fin!", 3.5f);
            }

            if (!_triggered10sWarn && _remainingTime <= 10f)
            {
                _triggered10sWarn = true;
                vespaDashHUD?.SetTimerWarningState(true, true);
                waterVignetteOverlay?.SetWarningLevel(0.90f, true);

                if (audio != null)
                {
                    if (heartbeatAndBubbles10sSFX != null && audio.timer10sHeartbeat == null)
                    {
                        audio.timer10sHeartbeat = heartbeatAndBubbles10sSFX;
                    }
                    audio.StartLowTimeHeartbeat();
                }
                else if (heartbeatAndBubbles10sSFX != null)
                {
                    PlaySFX2D(heartbeatAndBubbles10sSFX, null);
                }

                PlaySageVoice(sageHurryWarningClip, audio != null ? audio.voTimer10s : null);
                SendVRHaptic(0.65f, 0.25f); // HAP-18 low-time haptic warning
                subtitleBar?.ShowSubtitle("Sage", "Fin, hurry back to the water!", 3.5f);
            }
        }

        private void PlaySFX2D(AudioClip primaryClip, AudioClip fallbackClip)
        {
            AudioClip clip = primaryClip != null ? primaryClip : fallbackClip;
            if (clip == null) return;

            Track1AudioManager audio = Track1AudioManager.Instance;
            if (audio != null)
            {
                audio.PlayOneShot2D(clip);
            }
            else if (sageAudioSource != null)
            {
                sageAudioSource.PlayOneShot(clip);
            }
        }

        private void PlaySageVoice(AudioClip primaryClip, AudioClip fallbackClip)
        {
            AudioClip clip = primaryClip != null ? primaryClip : fallbackClip;
            if (clip == null) return;

            Track1AudioManager audio = Track1AudioManager.Instance;
            if (audio != null)
            {
                audio.PlaySageVO(clip);
            }
            else if (sageAudioSource != null)
            {
                sageAudioSource.Stop();
                sageAudioSource.clip = clip;
                sageAudioSource.Play();
            }
        }

        private void HighlightNextTarget()
        {
            SetAllCheckpointHighlightsOff();
            int totalCps = checkpoints != null ? checkpoints.Length : 0;
            if (_nextCheckpointIndex < totalCps && checkpoints[_nextCheckpointIndex] != null)
            {
                checkpoints[_nextCheckpointIndex].SetActiveHighlight(true);
            }
            else if (finishLine != null)
            {
                finishLine.SetActiveHighlight(true);
            }
        }

        private void SetAllCheckpointHighlightsOff()
        {
            if (checkpoints != null)
            {
                foreach (TrackCheckpoint cp in checkpoints)
                    cp?.SetActiveHighlight(false);
            }
            finishLine?.SetActiveHighlight(false);
        }

        private void FlashCheckpointCyan()
        {
            if (dashCheckpointFlashText == null) return;
            if (_cpFlashCoroutine != null) StopCoroutine(_cpFlashCoroutine);
            _cpFlashCoroutine = StartCoroutine(FlashTextRoutine());
        }

        private IEnumerator FlashTextRoutine()
        {
            dashCheckpointFlashText.color = CyanFlashColor;
            yield return new WaitForSeconds(0.55f);
            dashCheckpointFlashText.color = _cpOriginalColor;
        }

        private void PositionCardInFrontOfGaze(Transform card, float distanceMeters, float pitchBelowEyeDeg)
        {
            Transform cam = vrCamera != null ? vrCamera : (Camera.main != null ? Camera.main.transform : null);
            if (cam == null || card == null) return;

            Vector3 flatFwd = new Vector3(cam.forward.x, 0f, cam.forward.z);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();

            float dropY = -Mathf.Tan(pitchBelowEyeDeg * Mathf.Deg2Rad) * distanceMeters;
            card.position = cam.position + flatFwd * distanceMeters + Vector3.up * dropY;
            card.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
        }

        private void SetPlayerInputLocked(bool locked)
        {
            if (playerMovementScriptsToLock != null)
            {
                foreach (MonoBehaviour script in playerMovementScriptsToLock)
                {
                    if (script != null) script.enabled = !locked;
                }
            }
        }

        private int CalculatePlayerPosition(out int totalRacers)
        {
            int aiCount = aiOpponents != null ? aiOpponents.Length : 0;
            totalRacers = 1 + aiCount;
            if (playerVespaRoot == null || aiCount == 0) return 1;

            Transform nextTarget = (_nextCheckpointIndex < (checkpoints?.Length ?? 0))
                ? checkpoints[_nextCheckpointIndex]?.transform
                : finishLine?.transform;
            if (nextTarget == null) return 1;

            float playerDistSqr = (playerVespaRoot.position - nextTarget.position).sqrMagnitude;
            int ahead = 0;
            for (int i = 0; i < aiOpponents.Length; i++)
            {
                if (aiOpponents[i] == null) continue;
                float aiDistSqr = (aiOpponents[i].position - nextTarget.position).sqrMagnitude;
                if (aiDistSqr < playerDistSqr) ahead++;
            }
            return 1 + ahead;
        }

        private void WireUIButtons()
        {
            if (rewardSummaryCard != null)
            {
                rewardSummaryCard.OnContinueClicked.RemoveListener(ContinueToCave);
                rewardSummaryCard.OnContinueClicked.AddListener(ContinueToCave);
                rewardSummaryCard.OnRetryClicked.RemoveListener(RetryRace);
                rewardSummaryCard.OnRetryClicked.AddListener(RetryRace);
            }
            if (timesUpRestartCard != null && timesUpRestartCard != rewardSummaryCard)
            {
                timesUpRestartCard.OnRetryClicked.RemoveListener(RetryRace);
                timesUpRestartCard.OnRetryClicked.AddListener(RetryRace);
            }
        }

        private void EnsureAIBoatsCached()
        {
            if (aiVesbaBoats == null || aiVesbaBoats.Length == 0)
            {
                aiVesbaBoats = FindObjectsByType<VesbaAIBoat>(FindObjectsSortMode.None);
            }
        }

        private void SubscribeAIBoats()
        {
            EnsureAIBoatsCached();
            if (aiVesbaBoats == null) return;
            for (int i = 0; i < aiVesbaBoats.Length; i++)
            {
                if (aiVesbaBoats[i] == null) continue;
                aiVesbaBoats[i].OnBoatFinished -= NotifyRivalFinished;
                aiVesbaBoats[i].OnBoatFinished += NotifyRivalFinished;
            }
        }

        private void UnsubscribeAIBoats()
        {
            if (aiVesbaBoats == null) return;
            for (int i = 0; i < aiVesbaBoats.Length; i++)
            {
                if (aiVesbaBoats[i] == null) continue;
                aiVesbaBoats[i].OnBoatFinished -= NotifyRivalFinished;
            }
        }

        private void StartAllAIBoats()
        {
            EnsureAIBoatsCached();
            if (aiVesbaBoats == null) return;
            for (int i = 0; i < aiVesbaBoats.Length; i++)
            {
                if (aiVesbaBoats[i] != null) aiVesbaBoats[i].StartBoat();
            }
        }

        private void StopAllAIBoats()
        {
            EnsureAIBoatsCached();
            if (aiVesbaBoats == null) return;
            for (int i = 0; i < aiVesbaBoats.Length; i++)
            {
                if (aiVesbaBoats[i] != null) aiVesbaBoats[i].StopBoat();
            }
        }

        private void ResetAllAIBoats()
        {
            EnsureAIBoatsCached();
            if (aiVesbaBoats == null) return;
            for (int i = 0; i < aiVesbaBoats.Length; i++)
            {
                if (aiVesbaBoats[i] != null) aiVesbaBoats[i].ResetBoat();
            }
        }

        private static void SendVRHaptic(float amplitude, float duration)
        {
            var devices = new List<UnityEngine.XR.InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devices);
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                {
                    devices[i].SendHapticImpulse(0u, amplitude, duration);
                }
            }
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

        // Editor wiring helper
        public void ConfigureSceneReferences(
            Transform playerRoot,
            Rigidbody playerRb,
            Transform cam,
            Transform[] opponents,
            Animator sageAnim,
            TrackCheckpoint[] cps,
            TrackCheckpoint finish,
            GameObject cdRoot,
            TextMeshProUGUI cdTxt,
            RaceDashHUD dash,
            TextMeshProUGUI cpFlashTxt,
            WristTimerUI wrist,
            RewardSummaryCardUI summaryCard,
            LazyFollowSubtitleUI subtitle)
        {
            playerVespaRoot = playerRoot;
            playerVespaRigidbody = playerRb;
            vrCamera = cam;
            aiOpponents = opponents;
            sageAnimator = sageAnim;
            checkpoints = cps;
            finishLine = finish;
            countdownSignRoot = cdRoot;
            countdownText = cdTxt;
            vespaDashHUD = dash;
            dashCheckpointFlashText = cpFlashTxt;
            wristTimerUI = wrist;
            rewardSummaryCard = summaryCard;
            subtitleBar = subtitle;
        }
    }
}

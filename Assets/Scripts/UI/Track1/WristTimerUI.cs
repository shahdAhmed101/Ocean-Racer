using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OceanRacer.UI.Track1
{
    /// <summary>
    /// Controller for UI_001_HumanFormWristTimer.prefab.
    /// Diegetic 3D wrist-mounted countdown timer for Ocean Racer Level 1 (90s limit).
    /// Turns red with a gentle pulse at <= 30s, and pulses faster + fires warning events at <= 10s.
    /// </summary>
    [DisallowMultipleComponent]
    public class WristTimerUI : MonoBehaviour
    {
        public static readonly Color ColorNormal  = new Color(0.910f, 0.435f, 0.322f, 1f); // Coral Orange #E86F52
        public static readonly Color ColorWarning = new Color(0.906f, 0.298f, 0.235f, 1f); // Bright Red #E74C3C
        public static readonly Color ColorTextNormal = new Color(0.918f, 0.918f, 0.894f, 1f); // Off-White #EAEAE4
        public static readonly Color ColorUpgradeCyan = new Color(0.000f, 0.706f, 0.847f, 1f); // Cyan #00B4D8
        public static readonly Color ColorUpgradeCoral = new Color(1.000f, 0.498f, 0.314f, 1f); // Coral #FF7F50

        [Header("UI References")]
        [SerializeField] private Image progressRing;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private RectTransform pulseTarget;

        [Header("Timer Settings")]
        [SerializeField] private float totalDuration = 90f;
        [SerializeField] private bool autoStart = false;

        [Header("Warning Events")]
        [Tooltip("Fired once when remaining time reaches <= 30 seconds.")]
        public UnityEvent OnThirtySecondWarning;

        [Tooltip("Fired once when remaining time reaches <= 10 seconds (for heartbeat/bubble SFX & Sage cue).")]
        public UnityEvent OnTenSecondWarning;

        [Tooltip("Fired every whole second during the final 10 seconds for heartbeat/bubble audio pulse.")]
        public UnityEvent OnFinalCountdownTick;

        [Tooltip("Fired when countdown reaches 0.")]
        public UnityEvent OnTimeExpired;

        public event Action HeartbeatWarningTriggered;

        private float _remainingTime;
        private bool _isRunning;
        private bool _warned30;
        private bool _warned10;
        private int _lastWholeSecond = -1;
        private Vector3 _basePulseScale = Vector3.one;
        private Coroutine _upgradeFlashCoroutine;
        private bool _isPlayingUpgradeAnim;

        public float RemainingTime => _remainingTime;
        public bool IsRunning => _isRunning;

        private void Awake()
        {
            if (pulseTarget != null) _basePulseScale = pulseTarget.localScale;
            ResetTimer(totalDuration);
        }

        private void Start()
        {
            if (autoStart) StartTimer();
        }

        private void Update()
        {
            if (_isRunning && _remainingTime > 0f)
            {
                _remainingTime = Mathf.Max(0f, _remainingTime - Time.deltaTime);
                UpdateVisuals();
                CheckThresholds();

                if (_remainingTime <= 0f)
                {
                    _isRunning = false;
                    OnTimeExpired?.Invoke();
                }
            }

            UpdatePulseAnimation();
        }

        public void StartTimer()
        {
            _isRunning = true;
        }

        public void PauseTimer()
        {
            _isRunning = false;
        }

        public void ResetTimer(float durationSeconds = 90f)
        {
            if (_upgradeFlashCoroutine != null)
            {
                StopCoroutine(_upgradeFlashCoroutine);
                _upgradeFlashCoroutine = null;
            }
            _isPlayingUpgradeAnim = false;

            totalDuration = Mathf.Max(1f, durationSeconds);
            _remainingTime = totalDuration;
            _warned30 = false;
            _warned10 = false;
            _lastWholeSecond = Mathf.CeilToInt(_remainingTime);
            _isRunning = false;

            if (pulseTarget != null) pulseTarget.localScale = _basePulseScale;
            UpdateVisuals();
        }

        /// <summary>
        /// Visually animates the wrist timer upgrading to 03:00 (180s) with a Coral/Cyan glow flash
        /// during Sage's Track 1 honoring ceremony.
        /// </summary>
        public void PlayTimeUpgradeAnimation(float upgradedSeconds = 180f, float duration = 1.2f)
        {
            if (_upgradeFlashCoroutine != null) StopCoroutine(_upgradeFlashCoroutine);
            _isRunning = false;
            _upgradeFlashCoroutine = StartCoroutine(TimeUpgradeRoutine(upgradedSeconds, duration));
        }

        private System.Collections.IEnumerator TimeUpgradeRoutine(float targetSeconds, float duration)
        {
            _isPlayingUpgradeAnim = true;
            float startSec = _remainingTime;
            totalDuration = Mathf.Max(totalDuration, targetSeconds);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                _remainingTime = Mathf.Lerp(startSec, targetSeconds, eased);

                // Coral <-> Cyan celebratory shimmer
                float flashWave = 0.5f + 0.5f * Mathf.Sin(elapsed * 14f);
                Color glowColor = Color.Lerp(ColorUpgradeCyan, ColorUpgradeCoral, flashWave);

                if (progressRing != null)
                {
                    progressRing.fillAmount = Mathf.Clamp01(_remainingTime / totalDuration);
                    progressRing.color = glowColor;
                }

                if (timerText != null)
                {
                    int ceilSec = Mathf.CeilToInt(_remainingTime);
                    int mins = ceilSec / 60;
                    int secs = ceilSec % 60;
                    timerText.text = $"{mins:00}:{secs:00}";
                    timerText.color = Color.Lerp(ColorTextNormal, glowColor, 0.65f);
                }

                if (pulseTarget != null)
                {
                    float pop = 1f + 0.14f * Mathf.Sin(t * Mathf.PI);
                    pulseTarget.localScale = _basePulseScale * pop;
                }

                yield return null;
            }

            // Final crisp 03:00 cyan state
            _remainingTime = targetSeconds;
            if (progressRing != null)
            {
                progressRing.fillAmount = 1f;
                progressRing.color = ColorUpgradeCyan;
            }
            if (timerText != null)
            {
                int ceilSec = Mathf.CeilToInt(targetSeconds);
                timerText.text = $"{ceilSec / 60:00}:{ceilSec % 60:00}";
                timerText.color = ColorUpgradeCyan;
            }
            if (pulseTarget != null) pulseTarget.localScale = _basePulseScale;

            _isPlayingUpgradeAnim = false;
            _upgradeFlashCoroutine = null;
        }

        public void SetTimeRemaining(float seconds)
        {
            _remainingTime = Mathf.Clamp(seconds, 0f, totalDuration);
            UpdateVisuals();
            CheckThresholds();
        }

        public void ConfigureReferences(Image ring, TextMeshProUGUI text, RectTransform pulse)
        {
            progressRing = ring;
            timerText = text;
            pulseTarget = pulse;
            if (pulseTarget != null) _basePulseScale = pulseTarget.localScale;
        }

        private void UpdateVisuals()
        {
            bool inWarning = _remainingTime <= 30f;

            if (progressRing != null)
            {
                progressRing.fillAmount = totalDuration > 0f ? Mathf.Clamp01(_remainingTime / totalDuration) : 0f;
                progressRing.color = inWarning ? ColorWarning : ColorNormal;
            }

            if (timerText != null)
            {
                int ceilSec = Mathf.CeilToInt(_remainingTime);
                int mins = ceilSec / 60;
                int secs = ceilSec % 60;
                timerText.text = $"{mins:00}:{secs:00}";
                timerText.color = inWarning ? ColorWarning : ColorTextNormal;
            }
        }

        private void CheckThresholds()
        {
            if (!_warned30 && _remainingTime <= 30f)
            {
                _warned30 = true;
                OnThirtySecondWarning?.Invoke();
            }

            if (!_warned10 && _remainingTime <= 10f)
            {
                _warned10 = true;
                OnTenSecondWarning?.Invoke();
                HeartbeatWarningTriggered?.Invoke();
            }

            if (_remainingTime <= 10f && _remainingTime > 0f)
            {
                int whole = Mathf.CeilToInt(_remainingTime);
                if (whole != _lastWholeSecond)
                {
                    _lastWholeSecond = whole;
                    OnFinalCountdownTick?.Invoke();
                }
            }
        }

        private void UpdatePulseAnimation()
        {
            if (pulseTarget == null || _isPlayingUpgradeAnim) return;

            if (_remainingTime <= 10f && _remainingTime > 0f)
            {
                // Faster urgent pulse at <= 10s
                float s = 1f + 0.085f * Mathf.Abs(Mathf.Sin(Time.time * 8.5f));
                pulseTarget.localScale = _basePulseScale * s;
            }
            else if (_remainingTime <= 30f && _remainingTime > 0f)
            {
                // Gentle warning pulse at <= 30s
                float s = 1f + 0.045f * Mathf.Abs(Mathf.Sin(Time.time * 4.0f));
                pulseTarget.localScale = _basePulseScale * s;
            }
            else
            {
                pulseTarget.localScale = Vector3.Lerp(pulseTarget.localScale, _basePulseScale, Time.deltaTime * 8f);
            }
        }
    }
}

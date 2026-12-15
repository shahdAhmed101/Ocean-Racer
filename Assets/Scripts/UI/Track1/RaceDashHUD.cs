using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanRacer.UI.Track1
{
    /// <summary>
    /// Controller for UI_003_RaceDashHUD.prefab.
    /// Diegetic World-Space Vespa dashboard mounted on HUD_DashAnchor above the headlamp.
    /// Displays speedometer bar + km/h, checkpoint progress with glowing icons, lap counter, and race timer.
    /// </summary>
    [DisallowMultipleComponent]
    public class RaceDashHUD : MonoBehaviour
    {
        public static readonly Color ColorTurquoise = new Color(0.000f, 0.776f, 0.843f, 1f); // #00C6D7
        public static readonly Color ColorGolden    = new Color(0.910f, 0.722f, 0.420f, 1f); // #E8B86B
        public static readonly Color ColorGreen     = new Color(0.153f, 0.682f, 0.376f, 1f); // #27AE60
        public static readonly Color ColorPipOff    = new Color(0.157f, 0.620f, 0.608f, 0.32f);
        public static readonly Color ColorWarnRed   = new Color(0.906f, 0.298f, 0.235f, 1f); // #E74C3C
        public static readonly Color ColorTextLight = new Color(0.918f, 0.918f, 0.894f, 1f); // #EAEAE4

        [Header("Speedometer")]
        [SerializeField] private Image speedFillBar;
        [SerializeField] private TextMeshProUGUI speedText;
        [SerializeField] private float maxDisplayKmh = 60f;

        [Header("Checkpoints")]
        [SerializeField] private TextMeshProUGUI checkpointText;
        [SerializeField] private Image[] checkpointIcons;

        [Header("Lap & Race Timer")]
        [SerializeField] private TextMeshProUGUI lapText;
        [SerializeField] private TextMeshProUGUI raceTimeText;

        private bool _warn30;
        private bool _warn10;
        private Vector3 _timerBaseScale = Vector3.one;

        private void Awake()
        {
            if (raceTimeText != null) _timerBaseScale = raceTimeText.rectTransform.localScale;
        }

        private void Update()
        {
            if (raceTimeText == null) return;
            if (_warn10)
            {
                float pulse = Mathf.Abs(Mathf.Sin(Time.time * 8.5f));
                raceTimeText.rectTransform.localScale = _timerBaseScale * (1f + 0.08f * pulse);
                Color c = ColorWarnRed;
                c.a = Mathf.Lerp(0.72f, 1f, pulse);
                raceTimeText.color = c;
            }
            else if (_warn30)
            {
                float pulse = Mathf.Abs(Mathf.Sin(Time.time * 4.0f));
                raceTimeText.rectTransform.localScale = _timerBaseScale * (1f + 0.045f * pulse);
                Color c = ColorWarnRed;
                c.a = Mathf.Lerp(0.78f, 1f, pulse);
                raceTimeText.color = c;
            }
            else
            {
                raceTimeText.rectTransform.localScale = _timerBaseScale;
            }
        }

        public void SetTimerWarningState(bool warning30s, bool critical10s)
        {
            _warn30 = warning30s;
            _warn10 = critical10s;
            if (raceTimeText != null)
            {
                raceTimeText.color = (warning30s || critical10s) ? ColorWarnRed : ColorTextLight;
                if (!warning30s && !critical10s)
                {
                    raceTimeText.rectTransform.localScale = _timerBaseScale;
                }
            }
        }

        public void UpdateSpeed(float kmh)
        {
            float clamped = Mathf.Max(0f, kmh);
            float t = maxDisplayKmh > 0f ? Mathf.Clamp01(clamped / maxDisplayKmh) : 0f;

            if (speedText != null)
            {
                speedText.text = $"{Mathf.RoundToInt(clamped):00}";
            }

            if (speedFillBar != null)
            {
                speedFillBar.fillAmount = t;
                speedFillBar.color = Color.Lerp(ColorTurquoise, ColorGolden, Mathf.SmoothStep(0.55f, 1f, t));
            }
        }

        public void UpdateCheckpoint(int current, int total)
        {
            int safeTotal = Mathf.Max(1, total);
            int safeCurrent = Mathf.Clamp(current, 0, safeTotal);

            if (checkpointText != null)
            {
                checkpointText.text = $"CP {safeCurrent} / {safeTotal}";
            }

            if (checkpointIcons != null)
            {
                for (int i = 0; i < checkpointIcons.Length; i++)
                {
                    if (checkpointIcons[i] == null) continue;
                    bool reached = i < safeCurrent;
                    checkpointIcons[i].color = reached ? ColorGreen : ColorPipOff;
                    checkpointIcons[i].transform.localScale = reached ? Vector3.one * 1.15f : Vector3.one;
                }
            }
        }

        public void UpdateLap(int current, int total)
        {
            if (lapText != null)
            {
                lapText.text = $"LAP {Mathf.Max(1, current)} / {Mathf.Max(1, total)}";
            }
        }

        public void UpdateRaceTime(float seconds)
        {
            if (raceTimeText != null)
            {
                float s = Mathf.Max(0f, seconds);
                int mins = Mathf.FloorToInt(s / 60f);
                float rem = s - mins * 60f;
                raceTimeText.text = $"{mins:00}:{rem:00.0}";
            }
        }

        public void ConfigureReferences(
            Image speedBar,
            TextMeshProUGUI speedLabel,
            TextMeshProUGUI cpLabel,
            Image[] cpPips,
            TextMeshProUGUI lapLabel,
            TextMeshProUGUI timeLabel)
        {
            speedFillBar = speedBar;
            speedText = speedLabel;
            checkpointText = cpLabel;
            checkpointIcons = cpPips;
            lapText = lapLabel;
            raceTimeText = timeLabel;
        }
    }
}

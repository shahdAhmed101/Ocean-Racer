using UnityEngine;
using UnityEngine.UI;

namespace OceanRacer.UI.Track1
{
    /// <summary>
    /// VR-comfortable blue water vignette overlay mounted subtly around the edges of the VR HUD.
    /// Fades in smoothly at <= 30s remaining and intensifies gently at <= 10s remaining.
    /// Keeps the center of the player's view 100% clear for VR comfort.
    /// </summary>
    [DisallowMultipleComponent]
    public class WaterVignetteOverlay : MonoBehaviour
    {
        [Header("UI Reference")]
        [SerializeField] private Image vignetteImage;

        [Header("Visual Settings")]
        [SerializeField] private Color waterTint = new Color(0.169f, 0.549f, 0.720f, 1f); // Ocean Blue #2B8CB8
        [SerializeField] private float maxAlpha = 0.42f;
        [SerializeField] private float fadeSpeed = 3.0f;
        [SerializeField] private float pulseAmplitude = 0.08f;
        [SerializeField] private float pulseSpeedNormal = 2.5f;
        [SerializeField] private float pulseSpeedCritical = 5.5f;

        private float _targetIntensity;
        private float _currentIntensity;
        private bool _isCritical;

        private void Awake()
        {
            if (vignetteImage == null)
                vignetteImage = GetComponentInChildren<Image>(true);

            ApplyAlpha(0f);
        }

        private void Update()
        {
            if (vignetteImage == null) return;

            _currentIntensity = Mathf.MoveTowards(_currentIntensity, _targetIntensity, fadeSpeed * Time.deltaTime);

            if (_currentIntensity <= 0.001f && _targetIntensity <= 0.001f)
            {
                if (vignetteImage.enabled)
                {
                    ApplyAlpha(0f);
                    vignetteImage.enabled = false;
                }
                return;
            }

            if (!vignetteImage.enabled) vignetteImage.enabled = true;

            float pulseFreq = _isCritical ? pulseSpeedCritical : pulseSpeedNormal;
            float pulse = Mathf.Sin(Time.time * pulseFreq) * pulseAmplitude * _currentIntensity;
            float alpha = Mathf.Clamp01((_currentIntensity * maxAlpha) + pulse);
            ApplyAlpha(alpha);
        }

        /// <summary>
        /// Sets the vignette intensity (0 = off, 0.55 = 30s warning, 0.9 = 10s critical).
        /// </summary>
        public void SetWarningLevel(float intensity, bool isCritical = false)
        {
            _targetIntensity = Mathf.Clamp01(intensity);
            _isCritical = isCritical;
            if (_targetIntensity > 0.001f && vignetteImage != null && !vignetteImage.enabled)
            {
                vignetteImage.enabled = true;
            }
        }

        public void HideImmediate()
        {
            _targetIntensity = 0f;
            _currentIntensity = 0f;
            _isCritical = false;
            ApplyAlpha(0f);
            if (vignetteImage != null) vignetteImage.enabled = false;
        }

        public void Configure(Image img)
        {
            vignetteImage = img;
            ApplyAlpha(0f);
        }

        private void ApplyAlpha(float alpha)
        {
            if (vignetteImage == null) return;
            Color c = waterTint;
            c.a = alpha;
            vignetteImage.color = c;
        }
    }
}

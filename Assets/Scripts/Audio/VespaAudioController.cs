using UnityEngine;

namespace OceanRacer.Audio
{
    /// <summary>
    /// 3D VR Vehicle Audio Controller for the Player Vespa (VEH-001).
    /// Dynamically pitch-shifts engineIdleLoop and crossfades engineRevLoop + tyreSandLoop
    /// across 0 to 45 km/h (12.5 m/s) with Quest 3 VR-comfortable 3D spatial settings
    /// (Spatial Blend 1.0, Min 1m, Max 30m, Doppler Level 0).
    /// </summary>
    [DisallowMultipleComponent]
    public class VespaAudioController : MonoBehaviour
    {
        [Header("Vespa Audio Clips")]
        [Tooltip("SFX-26: Engine idle loop")]
        public AudioClip engineIdleLoop;
        [Tooltip("SFX-27: Engine rev/acceleration loop")]
        public AudioClip engineRevLoop;
        [Tooltip("SFX-28: Brake squeal one-shot")]
        public AudioClip brakeSqueal;
        [Tooltip("SFX-29: Tyres rolling on beach sand loop")]
        public AudioClip tyreSandLoop;

        [Header("Speed & Pitch Tuning")]
        [Tooltip("Top speed in m/s (12.5 m/s = 45 km/h).")]
        [SerializeField] private float maxSpeedMps = 12.5f;
        [SerializeField] private float idleMinPitch = 0.88f;
        [SerializeField] private float idleMaxPitch = 1.42f;
        [SerializeField] private float revMinPitch = 0.80f;
        [SerializeField] private float revMaxPitch = 1.55f;
        [SerializeField] private float sandMinPitch = 0.85f;
        [SerializeField] private float sandMaxPitch = 1.25f;
        [SerializeField] private float smoothing = 8f;

        [Header("Volume Mix")]
        [Range(0f, 1f)] [SerializeField] private float idleMaxVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float revMaxVolume = 0.72f;
        [Range(0f, 1f)] [SerializeField] private float sandMaxVolume = 0.50f;
        [Range(0f, 1f)] [SerializeField] private float brakeVolume = 0.75f;

        [Header("3D Spatial Settings (VR Spec)")]
        [SerializeField] private float minDistance = 1f;
        [SerializeField] private float maxDistance = 30f;

        private Rigidbody _rb;
        private AudioSource _idleSource;
        private AudioSource _revSource;
        private AudioSource _sandSource;
        private AudioSource _brakeSource;

        private float _smoothedSpeed;
        private float _externalSpeedMps = -1f;
        private float _lastBrakeTime = -10f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _idleSource  = CreateVehicleSource("Audio_EngineIdle", engineIdleLoop, true);
            _revSource   = CreateVehicleSource("Audio_EngineRev",  engineRevLoop,  true);
            _sandSource  = CreateVehicleSource("Audio_TyreSand",   tyreSandLoop,   true);
            _brakeSource = CreateVehicleSource("Audio_BrakeSFX",   null,           false);
        }

        private void OnEnable()
        {
            StartLoopIfAssigned(_idleSource, engineIdleLoop);
            StartLoopIfAssigned(_revSource,  engineRevLoop);
            StartLoopIfAssigned(_sandSource, tyreSandLoop);
        }

        private void OnDisable()
        {
            if (_idleSource != null) _idleSource.Stop();
            if (_revSource != null) _revSource.Stop();
            if (_sandSource != null) _sandSource.Stop();
        }

        private void Update()
        {
            float rawSpeed = _externalSpeedMps >= 0f
                ? _externalSpeedMps
                : (_rb != null ? _rb.linearVelocity.magnitude : 0f);

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, rawSpeed, Time.deltaTime * smoothing);
            float t = maxSpeedMps > 0.01f ? Mathf.Clamp01(_smoothedSpeed / maxSpeedMps) : 0f;

            // 1. Engine Idle: pitch shifts smoothly up and gently recedes as rev loop takes over
            if (_idleSource != null)
            {
                _idleSource.pitch = Mathf.Lerp(idleMinPitch, idleMaxPitch, t);
                _idleSource.volume = Mathf.Lerp(idleMaxVolume, idleMaxVolume * 0.35f, t);
            }

            // 2. Engine Rev: crossfades in smoothly with speed and climbs in pitch
            if (_revSource != null)
            {
                _revSource.pitch = Mathf.Lerp(revMinPitch, revMaxPitch, t);
                _revSource.volume = Mathf.SmoothStep(0f, revMaxVolume, Mathf.InverseLerp(0.08f, 0.85f, t));
            }

            // 3. Tyre Sand Loop: fades in cleanly once moving on the beach track
            if (_sandSource != null)
            {
                _sandSource.pitch = Mathf.Lerp(sandMinPitch, sandMaxPitch, t);
                _sandSource.volume = Mathf.SmoothStep(0f, sandMaxVolume, Mathf.InverseLerp(0.05f, 0.75f, t));
            }
        }

        /// <summary>
        /// Optional override if Vespa movement is driven kinematically rather than via Rigidbody velocity.
        /// Pass a negative value to resume automatic Rigidbody velocity tracking.
        /// </summary>
        public void SetSpeedMetersPerSecond(float speedMps)
        {
            _externalSpeedMps = speedMps;
        }

        /// <summary>
        /// Triggers the 3D brake squeal SFX with a brief cooldown to avoid rapid re-trigger spam.
        /// </summary>
        public void TriggerBrakeSqueal(float cooldownSeconds = 0.45f)
        {
            if (brakeSqueal == null || _brakeSource == null) return;
            if (Time.time - _lastBrakeTime < cooldownSeconds) return;

            _lastBrakeTime = Time.time;
            _brakeSource.PlayOneShot(brakeSqueal, brakeVolume);
        }

        private AudioSource CreateVehicleSource(string childName, AudioClip clip, bool loop)
        {
            Transform existing = transform.Find(childName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);

            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();

            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 1.0f; // Full 3D spatialized VR audio
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f;   // VR comfort: zero Doppler distortion
            src.volume = 0f;
            return src;
        }

        private static void StartLoopIfAssigned(AudioSource src, AudioClip clip)
        {
            if (src == null || clip == null) return;
            if (src.clip != clip) src.clip = clip;
            if (!src.isPlaying) src.Play();
        }
    }
}

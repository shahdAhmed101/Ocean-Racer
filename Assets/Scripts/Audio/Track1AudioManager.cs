using System.Collections;
using UnityEngine;

namespace OceanRacer.Audio
{
    /// <summary>
    /// Singleton VR Audio Manager for "Ocean Racer — Level 1: Beach Beginner Race Track".
    /// Optimized for Meta Quest 3 / PC VR with automatic -8 dB music ducking (0.2s attack, 0.6s release)
    /// during Sage's voice-over lines and zero-GC pooled 3D one-shot playback.
    /// </summary>
    [DisallowMultipleComponent]
    public class Track1AudioManager : MonoBehaviour
    {
        public static Track1AudioManager Instance { get; private set; }

        // -8 dB in linear gain: 10^(-8 / 20) ~= 0.3981
        private const float DuckGainLinear = 0.39810717f;
        private const float DuckAttackSeconds = 0.2f;
        private const float DuckReleaseSeconds = 0.6f;

        [Header("Dedicated AudioSources")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfx2DSource;
        [SerializeField] private AudioSource heartbeatSource;
        [SerializeField] private AudioSource sageVOSource;

        [Header("Volume Settings")]
        [Range(0f, 1f)] [SerializeField] private float musicBaseVolume = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.90f;
        [Range(0f, 1f)] [SerializeField] private float voVolume = 1.00f;
        [Range(0f, 1f)] [SerializeField] private float heartbeatVolume = 0.80f;

        [Header("Music Clips")]
        [Tooltip("MUS-03: Level 1 Race Music Loop")]
        public AudioClip raceMusicLoop;
        [Tooltip("MUS-06: Race Victory Music")]
        public AudioClip victoryMusic;

        [Header("Sage Voice-Over (VO) Clips")]
        [Tooltip("VO-17: Pre-race briefing")]
        public AudioClip voPreRace;
        [Tooltip("VO-18: Race win congratulations")]
        public AudioClip voRaceWin;
        [Tooltip("VO-20: 30 seconds remaining warning")]
        public AudioClip voTimer30s;
        [Tooltip("VO-21: 10 seconds remaining warning")]
        public AudioClip voTimer10s;
        [Tooltip("VO-25: Gentle retry encouragement")]
        public AudioClip voRetry;

        [Header("2D Race & UI SFX Clips")]
        [Tooltip("SFX-31a: Race start countdown tick (played on 3, 2, 1)")]
        public AudioClip countdownTick;
        [Tooltip("SFX-31b: Race start countdown GO! cue")]
        public AudioClip countdownGo;
        [Tooltip("SFX-34: Crossing finish line")]
        public AudioClip finishLine;
        [Tooltip("SFX-35: Race victory fanfare")]
        public AudioClip raceVictory;
        [Tooltip("SFX-36: Reward +180s time unlock chime")]
        public AudioClip rewardTimeUp;
        [Tooltip("SFX-37: 30s timer warning chime")]
        public AudioClip timer30sWarn;
        [Tooltip("SFX-38: 10s low-time heartbeat loop")]
        public AudioClip timer10sHeartbeat;
        [Tooltip("SFX-39: Time's up buzzer")]
        public AudioClip timesUp;
        [Tooltip("SFX-21: UI button hover")]
        public AudioClip uiHover;
        [Tooltip("SFX-22: UI button select")]
        public AudioClip uiSelect;

        [Header("3D Gameplay SFX Clips")]
        [Tooltip("SFX-32: Passing through a checkpoint gate")]
        public AudioClip checkpointPass;
        [Tooltip("SFX-33: Bumping an obstacle rock/tire")]
        public AudioClip obstacleBump;

        [Header("3D One-Shot Pool (Quest 3 Zero-GC)")]
        [SerializeField] private int pooled3DSourcesCount = 4;

        private AudioSource[] _pool3D;
        private int _poolIndex;
        private float _currentDuckMultiplier = 1f;
        private Coroutine _duckCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureSources();
            Build3DPool();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // PUBLIC API
        // =====================================================================

        public void PlayRaceMusic()
        {
            if (musicSource == null || raceMusicLoop == null) return;
            musicSource.clip = raceMusicLoop;
            musicSource.loop = true;
            musicSource.volume = musicBaseVolume * _currentDuckMultiplier;
            musicSource.Play();
        }

        public void PlayVictoryMusic()
        {
            if (musicSource == null || victoryMusic == null) return;
            musicSource.clip = victoryMusic;
            musicSource.loop = false;
            musicSource.volume = musicBaseVolume * _currentDuckMultiplier;
            musicSource.Play();
        }

        public void StopMusic()
        {
            if (musicSource != null)
            {
                musicSource.Stop();
            }
        }

        /// <summary>
        /// Plays a Sage voice-over clip on the 3D Sage VO source and automatically ducks music
        /// by -8 dB (0.2s attack, 0.6s release) for the duration of the clip.
        /// </summary>
        public void PlaySageVO(AudioClip clip)
        {
            if (clip == null || sageVOSource == null) return;

            sageVOSource.Stop();
            sageVOSource.clip = clip;
            sageVOSource.volume = voVolume;
            sageVOSource.Play();

            if (_duckCoroutine != null)
            {
                StopCoroutine(_duckCoroutine);
            }
            _duckCoroutine = StartCoroutine(DuckMusicForVO(clip.length));
        }

        public void PlayOneShot2D(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || sfx2DSource == null) return;
            sfx2DSource.PlayOneShot(clip, sfxVolume * Mathf.Clamp01(volumeScale));
        }

        /// <summary>
        /// Plays the 2D countdown tick cue ("3", "2", "1") as a zero-spatial-blend OneShot.
        /// </summary>
        public void PlayCountdownTick()
        {
            if (countdownTick == null || sfx2DSource == null) return;
            sfx2DSource.spatialBlend = 0f;
            sfx2DSource.PlayOneShot(countdownTick, sfxVolume);
        }

        /// <summary>
        /// Plays the 2D countdown GO! cue as a zero-spatial-blend OneShot.
        /// </summary>
        public void PlayCountdownGo()
        {
            if (countdownGo == null || sfx2DSource == null) return;
            sfx2DSource.spatialBlend = 0f;
            sfx2DSource.PlayOneShot(countdownGo, sfxVolume);
        }

        public void PlayOneShot3D(AudioClip clip, Vector3 position, float volumeScale = 1f)
        {
            if (clip == null) return;
            if (_pool3D == null || _pool3D.Length == 0) Build3DPool();

            AudioSource src = _pool3D[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _pool3D.Length;

            src.transform.position = position;
            src.PlayOneShot(clip, sfxVolume * Mathf.Clamp01(volumeScale));
        }

        public void StartLowTimeHeartbeat()
        {
            if (heartbeatSource == null || timer10sHeartbeat == null) return;
            if (heartbeatSource.clip != timer10sHeartbeat)
            {
                heartbeatSource.clip = timer10sHeartbeat;
            }
            heartbeatSource.loop = true;
            heartbeatSource.volume = heartbeatVolume;
            if (!heartbeatSource.isPlaying)
            {
                heartbeatSource.Play();
            }
        }

        public void StopLowTimeHeartbeat()
        {
            if (heartbeatSource != null && heartbeatSource.isPlaying)
            {
                heartbeatSource.Stop();
            }
        }

        public void ConfigureSources(AudioSource music, AudioSource sfx2D, AudioSource heartbeat, AudioSource sageVO)
        {
            musicSource = music;
            sfx2DSource = sfx2D;
            heartbeatSource = heartbeat;
            sageVOSource = sageVO;
        }

        // =====================================================================
        // INTERNAL HELPERS
        // =====================================================================

        private IEnumerator DuckMusicForVO(float voDuration)
        {
            // Attack: smoothly duck music to -8 dB over 0.2s
            float startMult = _currentDuckMultiplier;
            float elapsed = 0f;
            while (elapsed < DuckAttackSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _currentDuckMultiplier = Mathf.Lerp(startMult, DuckGainLinear, Mathf.Clamp01(elapsed / DuckAttackSeconds));
                ApplyMusicVolume();
                yield return null;
            }
            _currentDuckMultiplier = DuckGainLinear;
            ApplyMusicVolume();

            // Hold while Sage is speaking
            float holdTime = Mathf.Max(0f, voDuration - DuckAttackSeconds);
            if (holdTime > 0f)
            {
                yield return new WaitForSecondsRealtime(holdTime);
            }

            // Release: smoothly restore music volume over 0.6s
            startMult = _currentDuckMultiplier;
            elapsed = 0f;
            while (elapsed < DuckReleaseSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _currentDuckMultiplier = Mathf.Lerp(startMult, 1f, Mathf.Clamp01(elapsed / DuckReleaseSeconds));
                ApplyMusicVolume();
                yield return null;
            }
            _currentDuckMultiplier = 1f;
            ApplyMusicVolume();
            _duckCoroutine = null;
        }

        private void ApplyMusicVolume()
        {
            if (musicSource != null)
            {
                musicSource.volume = musicBaseVolume * _currentDuckMultiplier;
            }
        }

        private void EnsureSources()
        {
            if (musicSource == null) musicSource = CreateChildSource("Music_Source", 0f, true, 1f, 500f);
            if (sfx2DSource == null) sfx2DSource = CreateChildSource("SFX2D_Source", 0f, false, 1f, 500f);
            if (heartbeatSource == null) heartbeatSource = CreateChildSource("Heartbeat_Source", 0f, true, 1f, 500f);
            if (sageVOSource == null) sageVOSource = CreateChildSource("SageVO_Source", 0.8f, false, 1f, 15f);
        }

        private void Build3DPool()
        {
            int count = Mathf.Max(1, pooled3DSourcesCount);
            _pool3D = new AudioSource[count];
            for (int i = 0; i < count; i++)
            {
                _pool3D[i] = CreateChildSource($"Pooled3DSFX_{i}", 1.0f, false, 1f, 30f);
            }
        }

        private AudioSource CreateChildSource(string childName, float spatialBlend, bool loop, float minDist, float maxDist)
        {
            Transform existing = transform.Find(childName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);

            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatialBlend;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f; // VR comfort: disable Doppler pitch warble
            return src;
        }
    }
}

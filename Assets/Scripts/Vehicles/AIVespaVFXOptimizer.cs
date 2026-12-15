using UnityEngine;

namespace OceanRacer.Vehicles
{
    /// <summary>
    /// Quest 3 / PC VR optimization script for VEH-004 AI Opponent Vespa.
    /// Polls squared distance to the main camera every 0.25s and disables/stops
    /// the exhaust ParticleSystem beyond 15m (sqrMagnitude > 225f).
    /// </summary>
    [DisallowMultipleComponent]
    public class AIVespaVFXOptimizer : MonoBehaviour
    {
        [Header("Exhaust VFX Reference")]
        [SerializeField] private ParticleSystem exhaustVFX;

        [Header("Distance Culling Settings")]
        [Tooltip("Maximum distance (meters) at which the exhaust VFX remains active.")]
        [SerializeField] private float cullDistance = 15f;

        [Tooltip("Interval in seconds between distance checks to avoid per-frame overhead.")]
        [SerializeField] private float checkInterval = 0.25f;

        private Transform _mainCamTransform;
        private float _cullDistanceSqr;
        private float _nextCheckTime;
        private bool _isVfxActive = true;

        private void Awake()
        {
            _cullDistanceSqr = cullDistance * cullDistance;

            if (exhaustVFX == null)
            {
                Transform vfxChild = transform.Find("VFX_EngineExhaust");
                if (vfxChild != null)
                {
                    exhaustVFX = vfxChild.GetComponent<ParticleSystem>();
                }
            }
        }

        private void OnEnable()
        {
            _cullDistanceSqr = cullDistance * cullDistance;
            // Stagger checks slightly across AI instances to smooth CPU frame times
            _nextCheckTime = Time.time + Random.Range(0f, checkInterval);
            CacheMainCamera();
        }

        private void Update()
        {
            if (exhaustVFX == null) return;
            if (Time.time < _nextCheckTime) return;

            _nextCheckTime = Time.time + checkInterval;

            if (_mainCamTransform == null)
            {
                CacheMainCamera();
                if (_mainCamTransform == null) return;
            }

            float sqrDist = (transform.position - _mainCamTransform.position).sqrMagnitude;
            bool shouldBeActive = sqrDist <= _cullDistanceSqr;

            if (shouldBeActive != _isVfxActive)
            {
                SetVfxState(shouldBeActive);
            }
        }

        private void CacheMainCamera()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                _mainCamTransform = cam.transform;
            }
        }

        private void SetVfxState(bool active)
        {
            _isVfxActive = active;
            if (exhaustVFX == null) return;

            if (active)
            {
                if (!exhaustVFX.gameObject.activeSelf)
                {
                    exhaustVFX.gameObject.SetActive(true);
                }
                if (!exhaustVFX.isPlaying)
                {
                    exhaustVFX.Play();
                }
            }
            else
            {
                exhaustVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                exhaustVFX.gameObject.SetActive(false);
            }
        }

        public void SetExhaustVFX(ParticleSystem ps)
        {
            exhaustVFX = ps;
        }
    }
}

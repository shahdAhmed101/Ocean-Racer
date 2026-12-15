using TMPro;
using UnityEngine;

namespace OceanRacer.UI.Track1
{
    /// <summary>
    /// Controller for UI_006_DialogueSubtitleBar.prefab.
    /// Lazy-follow World-Space subtitle strip positioned comfortably in the lower-center VR FOV (~1.5m away)
    /// with a horizontal yaw deadzone and smooth CanvasGroup fade-in/out.
    /// </summary>
    [DisallowMultipleComponent]
    public class LazyFollowSubtitleUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI speakerNameText;
        [SerializeField] private TextMeshProUGUI subtitleText;

        [Header("VR Lazy-Follow Comfort")]
        [SerializeField] private float followDistance = 1.5f;
        [SerializeField] private float verticalOffset = -0.34f;
        [SerializeField] private float yawDeadzoneDeg = 14f;
        [SerializeField] private float positionLerpSpeed = 5.5f;
        [SerializeField] private float rotationSlerpSpeed = 5.5f;
        [SerializeField] private float fadeSpeed = 6.0f;

        private Transform _camTransform;
        private float _targetYaw;
        private float _hideAtTime = -1f;
        private float _targetAlpha = 0f;
        private bool _initializedPose;

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            CacheCamera();
            SnapToCamera();
        }

        private void LateUpdate()
        {
            if (_camTransform == null)
            {
                CacheCamera();
                if (_camTransform == null) return;
            }

            // Lazy-follow horizontal yaw with comfortable VR deadzone (never rigidly face-locked)
            float camYaw = _camTransform.eulerAngles.y;
            if (!_initializedPose)
            {
                _targetYaw = camYaw;
                _initializedPose = true;
            }
            else
            {
                float deltaYaw = Mathf.DeltaAngle(_targetYaw, camYaw);
                if (Mathf.Abs(deltaYaw) > yawDeadzoneDeg)
                {
                    _targetYaw = Mathf.LerpAngle(_targetYaw, camYaw, Time.deltaTime * rotationSlerpSpeed);
                }
            }

            Quaternion yawRot = Quaternion.Euler(0f, _targetYaw, 0f);
            Vector3 desiredPos = _camTransform.position + yawRot * Vector3.forward * followDistance + Vector3.up * verticalOffset;
            Quaternion desiredRot = Quaternion.Euler(10f, _targetYaw, 0f);

            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * positionLerpSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * rotationSlerpSpeed);

            // Auto-fade timer
            if (_hideAtTime > 0f && Time.time >= _hideAtTime)
            {
                _targetAlpha = 0f;
                _hideAtTime = -1f;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, _targetAlpha, Time.deltaTime * fadeSpeed);
            }
        }

        public void ShowSubtitle(string speaker, string message, float duration = 4f)
        {
            if (speakerNameText != null) speakerNameText.text = speaker;
            if (subtitleText != null) subtitleText.text = message;

            _targetAlpha = 1f;
            _hideAtTime = duration > 0f ? Time.time + duration : -1f;

            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!_initializedPose) SnapToCamera();
        }

        public void HideSubtitle()
        {
            _targetAlpha = 0f;
            _hideAtTime = -1f;
        }

        private void CacheCamera()
        {
            Camera cam = Camera.main;
            if (cam != null) _camTransform = cam.transform;
        }

        private void SnapToCamera()
        {
            if (_camTransform == null) return;
            _targetYaw = _camTransform.eulerAngles.y;
            _initializedPose = true;
            Quaternion yawRot = Quaternion.Euler(0f, _targetYaw, 0f);
            transform.position = _camTransform.position + yawRot * Vector3.forward * followDistance + Vector3.up * verticalOffset;
            transform.rotation = Quaternion.Euler(10f, _targetYaw, 0f);
        }

        public void ConfigureReferences(CanvasGroup group, TextMeshProUGUI speakerLbl, TextMeshProUGUI bodyLbl)
        {
            canvasGroup = group;
            speakerNameText = speakerLbl;
            subtitleText = bodyLbl;
        }
    }
}

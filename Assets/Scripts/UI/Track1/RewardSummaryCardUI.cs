using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OceanRacer.UI.Track1
{
    /// <summary>
    /// Controller for UI_004_RewardSummaryCard.prefab (Pooled World-Space VR Modal).
    /// Spawns 1.8m in front of the VR camera at eye level and switches between
    /// Victory State ("VICTORY!" + "+180s Human-Form Time Unlocked!" + Continue)
    /// and Time's Up State ("TIME'S UP!" + Retry Race).
    /// </summary>
    [DisallowMultipleComponent]
    public class RewardSummaryCardUI : MonoBehaviour
    {
        public static readonly Color ColorVictoryGold = new Color(0.910f, 0.722f, 0.420f, 1f); // #E8B86B
        public static readonly Color ColorTimesUpCoral = new Color(0.910f, 0.435f, 0.322f, 1f); // #E86F52
        public static readonly Color ColorActionGreen  = new Color(0.153f, 0.682f, 0.376f, 1f); // #27AE60

        [Header("Placement")]
        [SerializeField] private float spawnDistance = 1.8f;

        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI finalTimeText;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private GameObject rewardBadgeRoot;
        [SerializeField] private TextMeshProUGUI rewardBadgeText;
        [SerializeField] private Button actionButton;
        [SerializeField] private Image actionButtonImage;
        [SerializeField] private TextMeshProUGUI actionButtonLabel;

        [Header("Button Callbacks")]
        public UnityEvent OnContinueClicked;
        public UnityEvent OnRetryClicked;

        private bool _isVictoryState;

        private void Awake()
        {
            if (actionButton != null)
            {
                actionButton.onClick.RemoveListener(HandleActionButton);
                actionButton.onClick.AddListener(HandleActionButton);
            }
        }

        public void ShowVictory(float finalRaceTimeSeconds, Transform vrCamera = null)
        {
            _isVictoryState = true;
            PositionInFrontOfCamera(vrCamera);
            gameObject.SetActive(true);

            if (headerText != null)
            {
                headerText.text = "VICTORY!";
                headerText.color = ColorVictoryGold;
            }

            if (finalTimeText != null)
            {
                int mins = Mathf.FloorToInt(finalRaceTimeSeconds / 60f);
                float rem = Mathf.Max(0f, finalRaceTimeSeconds - mins * 60f);
                finalTimeText.text = $"TIME  {mins:00}:{rem:00.0}";
                finalTimeText.gameObject.SetActive(true);
            }

            if (messageText != null)
            {
                messageText.text = "Sage: \"Awesome riding, Fin! You conquered the beach track!\"";
            }

            if (rewardBadgeRoot != null) rewardBadgeRoot.SetActive(true);
            if (rewardBadgeText != null) rewardBadgeText.text = "VICTORY! +180s Time Limit Unlocked";

            if (actionButtonLabel != null) actionButtonLabel.text = "Continue";
            if (actionButtonImage != null) actionButtonImage.color = ColorActionGreen;
        }

        public void ShowTimesUp(Transform vrCamera = null)
        {
            _isVictoryState = false;
            PositionInFrontOfCamera(vrCamera);
            gameObject.SetActive(true);

            if (headerText != null)
            {
                headerText.text = "TIME'S UP!";
                headerText.color = ColorTimesUpCoral;
            }

            if (finalTimeText != null)
            {
                finalTimeText.gameObject.SetActive(false);
            }

            if (messageText != null)
            {
                messageText.text = "Time's Up! Craft upgrades to race faster or try again!";
            }

            if (rewardBadgeRoot != null) rewardBadgeRoot.SetActive(false);

            if (actionButtonLabel != null) actionButtonLabel.text = "Retry Race";
            if (actionButtonImage != null) actionButtonImage.color = ColorTimesUpCoral;
        }

        public void ShowRivalDefeat(string rivalName = null, Transform vrCamera = null)
        {
            _isVictoryState = false;
            PositionInFrontOfCamera(vrCamera);
            gameObject.SetActive(true);

            if (headerText != null)
            {
                headerText.text = "RIVAL FINISHED FIRST!";
                headerText.color = ColorTimesUpCoral;
            }

            if (finalTimeText != null)
            {
                if (!string.IsNullOrEmpty(rivalName))
                {
                    finalTimeText.text = $"{rivalName} took 1st place";
                    finalTimeText.gameObject.SetActive(true);
                }
                else
                {
                    finalTimeText.gameObject.SetActive(false);
                }
            }

            if (messageText != null)
            {
                messageText.text = "A rival reached the finish line first! Try again!";
            }

            if (rewardBadgeRoot != null) rewardBadgeRoot.SetActive(false);

            if (actionButtonLabel != null) actionButtonLabel.text = "Retry Race";
            if (actionButtonImage != null) actionButtonImage.color = ColorTimesUpCoral;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void PositionInFrontOfCamera(Transform vrCamera = null)
        {
            Transform cam = vrCamera != null ? vrCamera : (Camera.main != null ? Camera.main.transform : null);
            if (cam == null) return;

            Vector3 flatForward = new Vector3(cam.forward.x, 0f, cam.forward.z);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            transform.position = cam.position + flatForward * spawnDistance;
            transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }

        private void HandleActionButton()
        {
            if (_isVictoryState) OnContinueClicked?.Invoke();
            else OnRetryClicked?.Invoke();
        }

        public void ConfigureReferences(
            TextMeshProUGUI header,
            TextMeshProUGUI timeLbl,
            TextMeshProUGUI body,
            GameObject badgeRoot,
            TextMeshProUGUI badgeLbl,
            Button btn,
            Image btnImg,
            TextMeshProUGUI btnLbl)
        {
            headerText = header;
            finalTimeText = timeLbl;
            messageText = body;
            rewardBadgeRoot = badgeRoot;
            rewardBadgeText = badgeLbl;
            actionButton = btn;
            actionButtonImage = btnImg;
            actionButtonLabel = btnLbl;
        }
    }
}

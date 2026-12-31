using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Oculus.Interaction;

public class PullAndCollectWithUI : MonoBehaviour
{
    [Header("الهدف اللي العنصر هييجي عنده")]
    public Transform targetAnchor;

    [Header("زرار السحب/الجمع")]
    public KeyCode collectKey = KeyCode.C;
    public float maxCollectDistance = 6f;

    [Header("حركة السحب")]
    public float pullDuration = 0.3f;
    public float endScaleMultiplier = 0.15f;
    public float stopDistanceFromAnchor = 0.55f;

    [Header("الفقاعات (اختياري)")]
    public ParticleSystem bubbleEffect;

    [Header("صورة الـ UI (حطي صورتك هنا)")]
    public Sprite popupSprite;
    public Vector2 imageSize = new Vector2(220f, 220f);
    public float showDuration = 4f;

    private Grabbable grabbable;
    private Rigidbody rb;
    private bool triggered = false;
    private int lastSelectingCount = 0;

    private static Canvas sharedCanvas;
    private static Image sharedImage;
    private static Coroutine hideRoutine;

    void Awake()
    {
        grabbable = GetComponent<Grabbable>();
        rb = GetComponent<Rigidbody>();

        if (targetAnchor == null && Camera.main != null)
            targetAnchor = Camera.main.transform;

        EnsureImageUI();
    }

    void Update()
    {
        if (triggered) return;

        if (grabbable != null)
        {
            int currentCount = grabbable.SelectingPointsCount;
            // Only count a new selection made while a grab button or pinch is held,
            // so snap zones and overlapping colliders can't collect items by themselves
            if (currentCount > lastSelectingCount && IsGrabPressed())
            {
                StartPull();
                return;
            }
            lastSelectingCount = currentCount;
        }

        if (collectKey != KeyCode.None && Input.GetKeyDown(collectKey))
        {
            Transform anchor = GetAnchor();
            if (anchor != null && Vector3.Distance(transform.position, anchor.position) <= maxCollectDistance)
            {
                StartPull();
            }
        }
    }

    Transform GetAnchor()
    {
        if (targetAnchor != null) return targetAnchor;
        if (Camera.main != null) return Camera.main.transform;
        return null;
    }

    public void StartPull()
    {
        if (triggered) return;
        triggered = true;
        Debug.Log($"[Collect] {name} at {Time.timeSinceLevelLoad:F1}s");

        if (grabbable != null)
            grabbable.enabled = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        StartCoroutine(PullRoutine());
    }

    static bool IsGrabPressed()
    {
        if (OVRInput.Get(OVRInput.Button.PrimaryHandTrigger | OVRInput.Button.SecondaryHandTrigger
                         | OVRInput.Button.PrimaryIndexTrigger | OVRInput.Button.SecondaryIndexTrigger)) return true;
        return OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.Hands); // hand-tracking pinch
    }

    // The hand closest to the item, or null if no hand/controller is being tracked
    Transform NearestHand()
    {
        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig == null) return null;

        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (var hand in new[] { rig.leftHandAnchor, rig.rightHandAnchor })
        {
            // An untracked hand stays exactly at the rig origin
            if (hand == null || hand.localPosition == Vector3.zero) continue;
            float d = Vector3.Distance(hand.position, transform.position);
            if (d < bestDistance) { best = hand; bestDistance = d; }
        }
        return best;
    }

    IEnumerator PullRoutine()
    {
        Vector3 startPos = transform.position;
        Vector3 startScale = transform.localScale;

        // Fly by the visible centre of the model, because its pivot can be far from the mesh
        var rend = GetComponentInChildren<Renderer>();
        Vector3 centerOffset = rend != null ? rend.bounds.center - startPos : Vector3.zero;

        Transform hand = NearestHand();
        float duration = 0.25f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            float scale = Mathf.Lerp(1f, 0.5f, eased);

            Transform cam = Camera.main != null ? Camera.main.transform : null;
            Vector3 target = hand != null ? hand.position
                : cam != null ? cam.position + cam.forward * 0.6f - cam.up * 0.2f
                : startPos + centerOffset;

            transform.localScale = startScale * scale;
            transform.position = Vector3.Lerp(startPos + centerOffset, target, eased) - centerOffset * scale;
            yield return null;
        }

        if (popupSprite != null) ShowSpriteForSeconds(popupSprite, imageSize, showDuration);

        gameObject.SetActive(false);
    }

    void SpawnBubblesAt(Vector3 pos)
    {
        if (bubbleEffect != null)
        {
            bubbleEffect.transform.position = pos;
            bubbleEffect.Play();
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = "Bubble";
            Destroy(bubble.GetComponent<Collider>());
            bubble.transform.position = pos + Random.insideUnitSphere * 0.25f;
            bubble.transform.localScale = Vector3.one * Random.Range(0.03f, 0.08f);

            var renderer = bubble.GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = new Color(0.72f, 0.95f, 1f, 0.65f);

            StartCoroutine(AnimateBubble(bubble.transform, Random.Range(0.8f, 1.6f), Random.Range(0.5f, 1.2f)));
        }
    }

    IEnumerator AnimateBubble(Transform b, float riseSpeed, float life)
    {
        float t = 0f;
        while (t < life && b != null)
        {
            t += Time.deltaTime;
            b.position += Vector3.up * riseSpeed * Time.deltaTime + Vector3.right * Mathf.Sin(t * 8f) * 0.08f * Time.deltaTime;
            yield return null;
        }
        if (b != null) Destroy(b.gameObject);
    }

    void EnsureImageUI()
    {
        if (sharedImage != null) return;

        GameObject canvasGO = new GameObject("CollectImageCanvas");
        sharedCanvas = canvasGO.AddComponent<Canvas>();
        sharedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        sharedCanvas.sortingOrder = 50;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        GameObject imgGO = new GameObject("CollectedPopupImage");
        imgGO.transform.SetParent(canvasGO.transform, false);

        RectTransform rect = imgGO.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -220f);
        rect.sizeDelta = imageSize;

        sharedImage = imgGO.AddComponent<Image>();
        sharedImage.preserveAspect = true;
        imgGO.SetActive(false);
    }

    void ShowSpriteForSeconds(Sprite sprite, Vector2 size, float duration)
    {
        if (sharedImage == null) return;

        RectTransform rect = sharedImage.GetComponent<RectTransform>();
        rect.sizeDelta = size;

        if (sprite != null)
        {
            sharedImage.sprite = sprite;
            sharedImage.color = Color.white;
        }
        else
        {
            sharedImage.sprite = null;
            sharedImage.color = new Color(0.55f, 0.88f, 0.96f, 0.75f);
        }

        sharedImage.gameObject.SetActive(true);

        if (hideRoutine != null)
            StopCoroutine(hideRoutine);

        hideRoutine = StartCoroutine(HideAfter(duration));
    }

    IEnumerator HideAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (sharedImage != null)
            sharedImage.gameObject.SetActive(false);
    }
}

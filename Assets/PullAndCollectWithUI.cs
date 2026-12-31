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
            // Ignore selections made while the scene is loading (e.g. by a snap zone), so nothing is collected by itself
            if (currentCount > 0 && lastSelectingCount == 0 && Time.timeSinceLevelLoad > 2f)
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

    IEnumerator PullRoutine()
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Vector3 startScale = transform.localScale;
        Vector3 endScale = startScale * endScaleMultiplier;

        float elapsed = 0f;
        while (elapsed < pullDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / pullDuration);
            float eased = t * t * (3f - 2f * t);

            Transform anchor = GetAnchor();
            if (anchor != null)
            {
                Vector3 endPos = anchor.position + anchor.forward * stopDistanceFromAnchor;
                transform.position = Vector3.Lerp(startPos, endPos, eased);
                transform.rotation = Quaternion.Slerp(startRot, anchor.rotation, eased);
            }

            transform.localScale = Vector3.Lerp(startScale, endScale, eased);
            yield return null;
        }

        SpawnBubblesAt(transform.position);
        ShowSpriteForSeconds(popupSprite, imageSize, showDuration);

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

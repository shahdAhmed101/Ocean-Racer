using System.Collections;
using System.Linq;
using OceanRacer.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using XR = UnityEngine.XR;

// Start menu, story messages, scene switching and player placement/bounds. Creates itself on play.
// Continue: A button / right trigger in VR, or Space / Enter / mouse click.
public class GameFlow : MonoBehaviour
{
    public const string Ocean = "OceanExploration";
    public const string Cave = "CaveWorkshop";
    public const string Race = "RaceTrack1";

    static bool menuShown;

    GameObject panel;
    TMP_Text title, body, hint, hud;
    GameObject hudPill;
    bool xrWasDown = true;
    Transform rig;
    Bounds area;
    bool hasArea, lockHeight;
    float rigY;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject(nameof(GameFlow));
        DontDestroyOnLoad(go);
        go.AddComponent<GameFlow>();
    }

    void Awake()
    {
        BuildUI();
        SceneManager.sceneLoaded += OnLoaded;
    }

    void Start() => StartCoroutine(RunScene());

    void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        StopAllCoroutines();
        Time.timeScale = 1f;
        panel.SetActive(false);
        SetHud("");
        rig = null;
        hasArea = lockHeight = false;
        StartCoroutine(RunScene());
    }

    IEnumerator RunScene()
    {
        yield return null; // let the scene's own Start methods run
        string scene = SceneManager.GetActiveScene().name;
        if (scene == Ocean) yield return OceanFlow();
        else if (scene == Cave) yield return CaveFlow();
        else if (scene == Race) yield return RaceFlow();
    }

    IEnumerator OceanFlow()
    {
        SetOceanBounds();
        if (!menuShown)
        {
            menuShown = true;
            yield return Say("<size=160%>OCEAN RACER</size>\n\nDive deep, gather waste, build your dream.", "start");
            yield return Say("Sage: Hello, little fish! I am slow, but thinking and creativity carry me through life.");
            yield return Say("Sage: Humans race Vespas on the surface. With a clever mind, you can build your own and win!");
        }
        var c = FindAnyObjectByType<UnderwaterCollector>();
        if (c == null || c.collectibles == null || c.collectibles.Length == 0) yield break;
        yield return Say("Sage: Find the 5 Vespa parts in the ocean. Grab them, or swim close and press C.\n\nE = up, Q = down.");

        int total = c.collectibles.Length, found = 0;
        while (found < total)
        {
            found = c.collectibles.Count(i => i == null || !i.activeInHierarchy);
            SetHud($"Parts collected  {found} / {total}");
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        SetHud("");
        yield return Say("Sage: Wonderful! You collected all the parts. The reef is cleaner already.\n\nI will take you to your cave now.");
        SceneManager.LoadScene(Cave);
    }

    IEnumerator CaveFlow()
    {
        EnterCave();
        yield return Say("Sage: Welcome to your cave workshop!\n\nPlace every part on its matching shadow to build your Vespa.");
        var parts = FindObjectsByType<SnapToGhost>(FindObjectsSortMode.None);
        if (parts.Length == 0) yield break;
        int done = 0;
        while (done < parts.Length)
        {
            done = parts.Count(p => p.IsSnapped);
            SetHud($"Vespa parts fitted  {done} / {parts.Length}");
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        SetHud("");
        yield return Say("Sage: Your Vespa is ready! Time for your first race.");
        SceneManager.LoadScene(Race);
    }

    IEnumerator RaceFlow()
    {
        SitOnVespa();
        yield return Say("Sage: You are in human form and on your Vespa. Finish the race before your time runs out!\n\nGood luck, Fin!", "race");
    }

    // ---------- player placement and boundaries ----------

    static Transform FindRig()
    {
        var ovr = FindAnyObjectByType<OVRCameraRig>();
        if (ovr != null) return ovr.transform;
        return Camera.main != null ? Camera.main.transform : null;
    }

    static void Freeze(Transform t)
    {
        foreach (var rb in t.GetComponentsInChildren<Rigidbody>())
            if (rb.GetComponent<Camera>() != null || rb.transform == t) rb.isKinematic = true;
        foreach (var cc in t.GetComponentsInChildren<CharacterController>()) cc.enabled = false;
    }

    // Moves the rig so that the player's eyes end up at the given point
    void PlaceEyes(Vector3 eyes)
    {
        var cam = Camera.main;
        rig.position += eyes - (cam != null ? cam.transform.position : rig.position);
    }

    void SetOceanBounds()
    {
        rig = FindRig();
        var t = Terrain.activeTerrain;
        if (rig == null || t == null) return;
        Vector3 size = t.terrainData.size;
        area = new Bounds(t.transform.position + size * 0.5f, size - new Vector3(4f, 0f, 4f));
        hasArea = true;
    }

    void EnterCave()
    {
        rig = FindRig();
        var floor = GameObject.Find("Cave_Floor");
        if (rig == null || floor == null || !floor.TryGetComponent(out Collider col)) return;
        Freeze(rig);
        area = col.bounds;
        PlaceEyes(new Vector3(area.center.x, area.max.y + 1.6f, area.center.z));
        rigY = rig.position.y;
        lockHeight = hasArea = true;
    }

    void SitOnVespa()
    {
        var vespa = FindAnyObjectByType<PlayerVespaController>();
        var r = FindRig();
        if (vespa == null || r == null || r.IsChildOf(vespa.transform)) return;
        Freeze(r);
        rig = r;
        var v = vespa.transform;
        rig.rotation = Quaternion.Euler(0f, v.eulerAngles.y, 0f);
        PlaceEyes(v.position + Vector3.up * 1.45f - v.forward * 0.25f);
        rig.SetParent(v, true);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;

        if (hasArea && rig != null)
        {
            Vector3 p = cam.transform.position;
            Vector3 fix = new Vector3(Mathf.Clamp(p.x, area.min.x, area.max.x) - p.x, 0f,
                                      Mathf.Clamp(p.z, area.min.z, area.max.z) - p.z);
            if (lockHeight) fix.y = rigY - rig.position.y; // no falling
            rig.position += fix;
        }

        // Keep the UI in front of the player's eyes
        var ui = panel.transform.parent;
        ui.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 1.2f, cam.transform.rotation);
    }

    // ---------- UI ----------

    const float AutoContinue = 15f; // never leave the player stuck if input is not detected

    static readonly Color Navy = new Color(0.03f, 0.13f, 0.22f, 0.96f);
    static readonly Color Aqua = new Color(0.25f, 0.85f, 0.9f);
    static readonly Color Sand = new Color(1f, 0.82f, 0.52f);

    IEnumerator Say(string message, string action = "Continue")
    {
        bool menu = action == "start";
        if (message.StartsWith("Sage: ")) { title.text = "SAGE THE TURTLE"; message = message.Substring(6); }
        else title.text = menu ? "OCEAN RACER" : "";
        title.fontSize = menu ? 84 : 36;
        if (menu) message = "Dive deep, gather waste,\nbuild your dream.";
        body.text = message;
        panel.SetActive(true);
        Time.timeScale = 0f;
        xrWasDown = true;

        float t = 0f;
        while (true)
        {
            yield return null;
            t += Time.unscaledDeltaTime;
            bool pressed = Pressed();
            if (t < 0.6f) continue; // avoid skipping by accident
            if (pressed || t >= AutoContinue) break;
            string verb = menu ? "START" : "CONTINUE";
            hint.text = $"{verb}  ({Mathf.CeilToInt(AutoContinue - t)})";
        }

        panel.SetActive(false);
        Time.timeScale = 1f;
        yield return null;
    }

    bool Pressed()
    {
        bool down = false;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var m = Mouse.current;
        if (k != null) down |= k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame;
        if (m != null) down |= m.leftButton.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        down |= Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
#endif
        // VR controllers: A or trigger on either hand
        bool xr = XrDown(XR.XRNode.RightHand) || XrDown(XR.XRNode.LeftHand);
        down |= xr && !xrWasDown;
        xrWasDown = xr;
        return down;
    }

    static bool XrDown(XR.XRNode node)
    {
        var d = XR.InputDevices.GetDeviceAtXRNode(node);
        if (!d.isValid) return false;
        return (d.TryGetFeatureValue(XR.CommonUsages.primaryButton, out bool a) && a)
            || (d.TryGetFeatureValue(XR.CommonUsages.triggerButton, out bool tr) && tr);
    }

    void SetHud(string text)
    {
        hud.text = text;
        hudPill.SetActive(text.Length > 0);
    }

    void BuildUI()
    {
        var canvas = new GameObject("GameUI", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1000, 700);
        canvas.transform.localScale = Vector3.one * 0.001f;

        var round = Rounded(40);
        panel = Box(canvas.transform, round, Aqua, Vector2.zero, new Vector2(868, 528)).gameObject;
        var card = Box(panel.transform, round, Navy, Vector2.zero, new Vector2(860, 520));
        title = Label(card, new Vector2(0, 180), new Vector2(780, 110), 36, Sand);
        title.fontStyle = FontStyles.Bold;
        Box(card, round, Aqua, new Vector2(0, 112), new Vector2(120, 6));
        body = Label(card, new Vector2(0, -15), new Vector2(740, 220), 42, Color.white);
        body.enableAutoSizing = true;
        body.fontSizeMin = 28;
        body.fontSizeMax = 42;
        var button = Box(card, round, Aqua, new Vector2(0, -180), new Vector2(380, 90));
        hint = Label(button, Vector2.zero, new Vector2(360, 80), 34, Navy);
        hint.fontStyle = FontStyles.Bold;
        Label(card, new Vector2(0, -242), new Vector2(780, 30), 22, Aqua).text = "A / trigger  •  Space / Enter / click";

        hudPill = Box(canvas.transform, round, Navy, new Vector2(0, 310), new Vector2(560, 80)).gameObject;
        hud = Label(hudPill.transform, Vector2.zero, new Vector2(540, 70), 34, Color.white);
        hudPill.SetActive(false);
        panel.SetActive(false);
    }

    static Transform Box(Transform parent, Sprite sprite, Color color, Vector2 pos, Vector2 size)
    {
        var img = new GameObject("Box", typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
        return img.transform;
    }

    // White rounded rectangle generated in code, so no image files are needed
    static Sprite Rounded(int r)
    {
        int n = r * 2 + 2;
        var tex = new Texture2D(n, n) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r), 0f);
                float dy = Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r), 0f);
                float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(r, r, r, r));
    }

    static TMP_Text Label(Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        var t = new GameObject("Text", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = size;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        return t;
    }
}

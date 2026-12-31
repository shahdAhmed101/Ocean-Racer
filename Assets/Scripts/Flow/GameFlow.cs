using System.Collections;
using System.Linq;
using OceanRacer.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Start menu, story messages, scene switching and player placement/bounds. Creates itself on play.
// Continue: A button / right trigger in VR, or Space / Enter / mouse click.
public class GameFlow : MonoBehaviour
{
    public const string Ocean = "OceanExploration";
    public const string Cave = "CaveWorkshop";
    public const string Race = "RaceTrack1";

    static bool menuShown;

    GameObject panel;
    TMP_Text body, hint, hud;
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
        hud.text = "";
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
            hud.text = $"Parts collected: {found} / {total}";
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        hud.text = "";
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
            hud.text = $"Vespa parts fitted: {done} / {parts.Length}";
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        hud.text = "";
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

    IEnumerator Say(string message, string action = "continue")
    {
        body.text = message;
        hint.text = $"Press A / Space to {action}";
        panel.SetActive(true);
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(0.6f); // avoid skipping by accident
        while (!Pressed()) yield return null;
        panel.SetActive(false);
        Time.timeScale = 1f;
        yield return null;
    }

    static bool Pressed() =>
        Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0)
        || OVRInput.GetDown(OVRInput.Button.One) || OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger);

    void BuildUI()
    {
        var canvas = new GameObject("GameUI", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1000, 700);
        canvas.transform.localScale = Vector3.one * 0.001f;

        panel = new GameObject("Panel", typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        panel.GetComponent<Image>().color = new Color(0.02f, 0.15f, 0.25f, 0.92f);
        ((RectTransform)panel.transform).sizeDelta = new Vector2(900, 480);

        body = Label(panel.transform, new Vector2(0, 40), new Vector2(820, 340), 44, Color.white);
        hint = Label(panel.transform, new Vector2(0, -190), new Vector2(820, 60), 32, new Color(0.4f, 0.95f, 1f));
        hud = Label(canvas.transform, new Vector2(0, 310), new Vector2(900, 60), 40, Color.white);
        panel.SetActive(false);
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

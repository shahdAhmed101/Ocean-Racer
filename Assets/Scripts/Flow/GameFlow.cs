using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Switches between the three scenes. Creates itself on play, so no scene setup is needed.
// Ocean: all items collected -> Cave. Cave: all Vespa parts snapped -> Race.
// Race: the existing "Continue" button loads CaveWorkshop (Track1RaceManager).
public class GameFlow : MonoBehaviour
{
    public const string Ocean = "OceanExploration";
    public const string Cave = "CaveWorkshop";
    public const string Race = "RaceTrack1";

    const float Delay = 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject(nameof(GameFlow));
        DontDestroyOnLoad(go);
        go.AddComponent<GameFlow>();
    }

    IEnumerator Start()
    {
        var wait = new WaitForSeconds(0.5f);
        while (true)
        {
            string scene = SceneManager.GetActiveScene().name;
            string next = null;
            if (scene == Ocean && AllCollected()) next = Cave;
            else if (scene == Cave && AllSnapped()) next = Race;

            if (next != null)
            {
                yield return new WaitForSeconds(Delay);
                // Skip if a debug key already changed the scene
                if (SceneManager.GetActiveScene().name == scene)
                    yield return SceneManager.LoadSceneAsync(next);
            }
            yield return wait;
        }
    }

    static bool AllCollected()
    {
        var c = FindAnyObjectByType<UnderwaterCollector>();
        return c != null && c.collectibles != null && c.collectibles.Length > 0
            && c.collectibles.All(i => i == null || !i.activeInHierarchy);
    }

    static bool AllSnapped()
    {
        var parts = FindObjectsByType<SnapToGhost>(FindObjectsInactive.Exclude);
        return parts.Length > 0 && parts.All(p => p.IsSnapped);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // Test shortcuts: keys 1, 2, 3
    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        if (k.digit1Key.wasPressedThisFrame) SceneManager.LoadScene(Ocean);
        if (k.digit2Key.wasPressedThisFrame) SceneManager.LoadScene(Cave);
        if (k.digit3Key.wasPressedThisFrame) SceneManager.LoadScene(Race);
#endif
    }
#endif
}

using UnityEngine;
using UnityEngine.SceneManagement;

// Simple sounds made in code: underwater ambience in the ocean scene, and a "bloop" when grabbing.
public class SeaSounds : MonoBehaviour
{
    const int Rate = 44100;
    const float WaterSurfaceY = 3f;
    const float SeaVolume = 0.35f;
    const float GrabVolume = 0.7f;

    static SeaSounds instance;
    AudioSource sea, effects;
    AudioClip grab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject(nameof(SeaSounds));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SeaSounds>();
    }

    public static void PlayGrab()
    {
        if (instance != null) instance.effects.PlayOneShot(instance.grab, GrabVolume);
    }

    void Awake()
    {
        sea = gameObject.AddComponent<AudioSource>();
        sea.clip = MakeSea(8);
        sea.loop = true;
        sea.volume = 0f;
        sea.Play();
        effects = gameObject.AddComponent<AudioSource>();
        grab = MakeBloop(0.18f);
    }

    void Update()
    {
        var cam = Camera.main;
        bool inOcean = SceneManager.GetActiveScene().name == GameFlow.Ocean;
        // Full volume underwater, quiet above the surface, silent in other scenes
        float target = !inOcean || cam == null ? 0f
            : cam.transform.position.y < WaterSurfaceY ? SeaVolume : SeaVolume * 0.3f;
        sea.volume = Mathf.MoveTowards(sea.volume, target, Time.unscaledDeltaTime * 0.5f);
    }

    // Low rumbling noise with a slow swell
    static AudioClip MakeSea(int seconds)
    {
        var data = new float[Rate * seconds];
        var random = new System.Random(1);
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            low += 0.02f * ((float)(random.NextDouble() * 2 - 1) - low);
            float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 2f * i / data.Length);
            data[i] = Mathf.Clamp(low * 5f * swell, -1f, 1f);
        }
        // Blend the end into the start so the loop has no click
        for (int i = 0; i < Rate / 10; i++)
        {
            int end = data.Length - Rate / 10 + i;
            data[end] = Mathf.Lerp(data[end], data[0], i / (Rate / 10f));
        }
        return Clip("Sea", data);
    }

    // Short rising tone, like a water drop
    static AudioClip MakeBloop(float seconds)
    {
        var data = new float[(int)(Rate * seconds)];
        float phase = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)data.Length;
            phase += 2f * Mathf.PI * Mathf.Lerp(350f, 900f, t) / Rate;
            data[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t);
        }
        return Clip("Grab", data);
    }

    static AudioClip Clip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

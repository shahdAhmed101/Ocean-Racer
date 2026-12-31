using UnityEngine;

public class UnderwaterSwimController : MonoBehaviour
{
    [Header("Movement Speeds")]
    public float moveSpeed = 5f;
    public float verticalSpeed = 4f;
    public float waterSurfaceY = 3f;

    [Header("Terrain Collision / Floor Clamp")]
    public Terrain targetTerrain;
    public float minHeightAboveTerrain = 0.5f;

    [Header("Underwater Water Look (Like Reference)")]
    public Color underwaterFogColor = new Color(0.11f, 0.72f, 0.92f, 1f);
    public Color deepWaterBackgroundColor = new Color(0.05f, 0.52f, 0.78f, 1f);
    public float fogStartDistance = 1.5f;
    public float fogEndDistance = 26f;

    [Header("Camera / Eye Reference")]
    public Transform referenceTransform;

    private CameraClearFlags defaultClearFlags;
    private Color defaultBackgroundColor;
    private bool defaultFogEnabled;
    private FogMode defaultFogMode;
    private Color defaultFogColor;
    private float defaultFogStart;
    private float defaultFogEnd;
    private bool cachedDefaults = false;

    private bool hasAtmosphereState = false;
    private bool lastUnderwaterState = false;

    private void Start()
    {
        ResolveCameraReference();
        if (targetTerrain == null)
        {
            targetTerrain = Terrain.activeTerrain;
        }
        CacheEnvironmentDefaults();
        ApplyAtmosphereIfNeeded(force: true);
    }

    private void ResolveCameraReference()
    {
        if (referenceTransform != null) return;

        if (Camera.main != null)
        {
            referenceTransform = Camera.main.transform;
            return;
        }

        Camera anyCam = GetComponentInChildren<Camera>();
        if (anyCam != null)
        {
            referenceTransform = anyCam.transform;
        }
    }

    private void CacheEnvironmentDefaults()
    {
        if (cachedDefaults) return;

        defaultFogEnabled = RenderSettings.fog;
        defaultFogMode = RenderSettings.fogMode;
        defaultFogColor = RenderSettings.fogColor;
        defaultFogStart = RenderSettings.fogStartDistance;
        defaultFogEnd = RenderSettings.fogEndDistance;

        Camera targetCam = GetTargetCamera();
        if (targetCam != null)
        {
            defaultClearFlags = targetCam.clearFlags;
            defaultBackgroundColor = targetCam.backgroundColor;
        }

        cachedDefaults = true;
    }

    private Camera GetTargetCamera()
    {
        if (referenceTransform != null)
        {
            Camera cam = referenceTransform.GetComponent<Camera>();
            if (cam != null) return cam;
        }
        return Camera.main;
    }

    private void Update()
    {
        ResolveCameraReference();

        // حركة أفقية (WASD أو الأسهم، وكذلك Thumbstick الأيسر في OVRInput)
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        Vector2 stickInput = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        if (stickInput.sqrMagnitude > 0.01f)
        {
            horizontal = stickInput.x;
            vertical = stickInput.y;
        }

        Vector3 forward = referenceTransform != null ? referenceTransform.forward : transform.forward;
        Vector3 right = referenceTransform != null ? referenceTransform.right : transform.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 moveDirection = (forward * vertical + right * horizontal);
        if (moveDirection.sqrMagnitude > 1f)
        {
            moveDirection.Normalize();
        }

        transform.position += moveDirection * moveSpeed * Time.deltaTime;

        // حركة صعود وهبوط:
        // E / R أو الزر A/X للصعود للأعلى، Q / F أو الزر B/Y للنزول للأسفل
        float verticalAxis = 0f;
        if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.R) || OVRInput.Get(OVRInput.Button.One))
        {
            verticalAxis += 1f;
        }
        if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.F) || OVRInput.Get(OVRInput.Button.Two))
        {
            verticalAxis -= 1f;
        }

        if (Mathf.Abs(verticalAxis) > 0.01f)
        {
            transform.position += Vector3.up * (verticalAxis * verticalSpeed * Time.deltaTime);
        }

        ClampAboveTerrain();
        ApplyAtmosphereIfNeeded(force: false);
    }

    private void LateUpdate()
    {
        // ضمان عدم اختراق الرملة بعد تحديثات الـ Simulator / Tracking
        ClampAboveTerrain();
        ApplyAtmosphereIfNeeded(force: false);
    }

    private float GetFloorYAt(Vector3 worldPos)
    {
        if (targetTerrain != null)
        {
            return targetTerrain.SampleHeight(worldPos) + targetTerrain.transform.position.y;
        }

        if (Physics.Raycast(worldPos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 50f))
        {
            return hit.point.y;
        }

        return 0f;
    }

    private void ClampAboveTerrain()
    {
        float rigFloorY = GetFloorYAt(transform.position);
        float minRigY = rigFloorY + minHeightAboveTerrain;

        if (transform.position.y < minRigY)
        {
            Vector3 pos = transform.position;
            pos.y = minRigY;
            transform.position = pos;
        }

        if (referenceTransform != null)
        {
            float eyeFloorY = GetFloorYAt(referenceTransform.position);
            float minEyeY = eyeFloorY + minHeightAboveTerrain;

            if (referenceTransform.position.y < minEyeY)
            {
                float diff = minEyeY - referenceTransform.position.y;
                Vector3 pos = transform.position;
                pos.y += diff;
                transform.position = pos;
            }
        }
    }

    private void ApplyAtmosphereIfNeeded(bool force)
    {
        CacheEnvironmentDefaults();

        float checkY = referenceTransform != null ? referenceTransform.position.y : transform.position.y;
        // Small margin so the view does not flicker when the head bobs at the water line
        float surface = waterSurfaceY + (lastUnderwaterState ? 0.2f : -0.2f);
        bool isUnderwater = checkY < surface;

        if (!force && hasAtmosphereState && isUnderwater == lastUnderwaterState)
        {
            return;
        }

        hasAtmosphereState = true;
        lastUnderwaterState = isUnderwater;

        Camera targetCam = GetTargetCamera();

        if (isUnderwater)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = underwaterFogColor;
            RenderSettings.fogStartDistance = fogStartDistance;
            RenderSettings.fogEndDistance = fogEndDistance;

            if (targetCam != null)
            {
                targetCam.clearFlags = CameraClearFlags.SolidColor;
                targetCam.backgroundColor = deepWaterBackgroundColor;
            }
        }
        else
        {
            RenderSettings.fog = defaultFogEnabled;
            RenderSettings.fogMode = defaultFogMode;
            RenderSettings.fogColor = defaultFogColor;
            RenderSettings.fogStartDistance = defaultFogStart;
            RenderSettings.fogEndDistance = defaultFogEnd;

            if (targetCam != null && cachedDefaults)
            {
                targetCam.clearFlags = defaultClearFlags;
                targetCam.backgroundColor = defaultBackgroundColor;
            }
        }
    }
}

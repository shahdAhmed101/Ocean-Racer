using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Rigidbody))]
public class SnapToGhost : MonoBehaviour
{
    [Header("Slot")]
    [Tooltip("Exact tag of this part's ghost, e.g. WheelFrontHint")]
    [SerializeField] private string requiredSlotTag;

    [Header("References")]
    [SerializeField] private Grabbable grabbable;
    [Tooltip("The child with the grab interaction (ISDK_HandGrabInteraction). Switched off after snapping when Lock After Snap is on.")]
    [SerializeField] private GameObject grabInteractionObject;

    [Header("Behaviour")]
    [SerializeField] private float snapDuration = 0.12f;
    [SerializeField] private bool hideGhostOnSnap = true;
    [SerializeField] private bool lockAfterSnap = true;
    [SerializeField] private bool autoSubscribe = true;
    [SerializeField] private bool debugLogs;

    [Header("Feedback")]
    [SerializeField] private AudioClip snapClip;
    [SerializeField, Range(0f, 1f)] private float snapVolume = 1f;
    [SerializeField] private UnityEvent onSnapped;

    private Rigidbody rb;
    private Transform currentSlot;
    private int holdCount;
    private bool snapped;

    public bool IsSnapped => snapped;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (grabbable == null) grabbable = GetComponent<Grabbable>();
    }

    private void OnEnable()
    {
        if (autoSubscribe && grabbable != null)
            grabbable.WhenPointerEventRaised += OnPointerEvent;
    }

    private void OnDisable()
    {
        if (autoSubscribe && grabbable != null)
            grabbable.WhenPointerEventRaised -= OnPointerEvent;
    }

    private void OnPointerEvent(PointerEvent evt)
    {
        switch (evt.Type)
        {
            case PointerEventType.Select:
                HandleSelect(evt);
                break;
            case PointerEventType.Unselect:
            case PointerEventType.Cancel:
                HandleUnselect(evt);
                break;
        }
    }

    // Public so they can also be wired from a PointableUnityEventWrapper if needed.
    public void HandleSelect(PointerEvent evt)
    {
        holdCount++;
    }

    public void HandleUnselect(PointerEvent evt)
    {
        holdCount = Mathf.Max(0, holdCount - 1);
        if (holdCount == 0) TrySnap();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (snapped) return;
        Transform slot = FindSlot(other);
        if (slot == null) return;
        currentSlot = slot;
        if (debugLogs) Debug.Log(name + " entered slot " + slot.name, this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (snapped) return;
        Transform slot = FindSlot(other);
        if (slot != null && slot == currentSlot) currentSlot = null;
    }

    private Transform FindSlot(Collider other)
    {
        if (string.IsNullOrEmpty(requiredSlotTag)) return null;
        for (Transform t = other.transform; t != null; t = t.parent)
        {
            if (t.CompareTag(requiredSlotTag)) return t;
        }
        return null;
    }

    private void TrySnap()
    {
        if (snapped) return;
        if (currentSlot == null)
        {
            if (debugLogs) Debug.Log(name + " released outside its slot.", this);
            return;
        }
        snapped = true;
        StartCoroutine(SnapRoutine(currentSlot));
    }

    private IEnumerator SnapRoutine(Transform target)
    {
        // Wait one frame so the Interaction SDK finishes its own release handling first.
        yield return null;

        if (lockAfterSnap && grabInteractionObject != null)
            grabInteractionObject.SetActive(false);

        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.useGravity = false;
        rb.isKinematic = true;

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        ComputeTargetPose(target, out Vector3 endPos, out Quaternion endRot);

        if (snapDuration > 0f)
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / snapDuration;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, k),
                                                 Quaternion.Slerp(startRot, endRot, k));
                yield return null;
            }
        }
        transform.SetPositionAndRotation(endPos, endRot);

        if (hideGhostOnSnap) target.gameObject.SetActive(false);

        if (lockAfterSnap)
        {
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        if (snapClip != null)
            AudioSource.PlayClipAtPoint(snapClip, transform.position, snapVolume);

        if (debugLogs) Debug.Log(name + " snapped into " + target.name, this);
        onSnapped.Invoke();
    }

        // Works out where the part's ROOT must go so that its mesh lands exactly on the ghost's mesh.
    private void ComputeTargetPose(Transform ghostRoot, out Vector3 pos, out Quaternion rot)
    {
        pos = ghostRoot.position;      // fallback: root onto root
        rot = ghostRoot.rotation;

        foreach (MeshFilter partMesh in GetComponentsInChildren<MeshFilter>())
        {
            if (partMesh.sharedMesh == null) continue;
            foreach (MeshFilter ghostMesh in ghostRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (ghostMesh.sharedMesh != partMesh.sharedMesh) continue;

                Matrix4x4 rootToMesh = transform.worldToLocalMatrix * partMesh.transform.localToWorldMatrix;
                Matrix4x4 target = ghostMesh.transform.localToWorldMatrix * rootToMesh.inverse;
                pos = target.GetColumn(3);
                rot = target.rotation;
                if (debugLogs) Debug.Log(name + ": aligned using mesh " + partMesh.sharedMesh.name, this);
                return;
            }
        }

        Debug.LogWarning(name + ": no matching mesh found in " + ghostRoot.name + ", used root-to-root alignment.", this);
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace OceanRacer.Vehicles
{
    /// <summary>
    /// Drives CHR_004_FinHumanChild's left and right arms/hands using an analytical Two-Bone IK solver
    /// so Fin's hands follow OVRCameraRig's LeftHandAnchor / RightHandAnchor with natural reach clamping
    /// and palm alignment, falling back smoothly to Handlebar_Assembly grips when hand tracking is idle.
    /// Also keeps default Meta VR hand/controller renderers hidden at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerCharacterVRHandsBinder : MonoBehaviour
    {
        [Header("VR Tracking Anchors (OVRCameraRig)")]
        [SerializeField] private Transform leftHandAnchor;
        [SerializeField] private Transform rightHandAnchor;

        [Header("Handlebar Fallback Anchors (Idle / Keyboard Driving)")]
        [SerializeField] private Transform handlebarAssembly;
        [SerializeField] private Transform leftHandlebarGrip;
        [SerializeField] private Transform rightHandlebarGrip;

        [Header("Fin Left Arm Rig Bones")]
        [SerializeField] private Transform leftUpperArm;
        [SerializeField] private Transform leftLowerArm;
        [SerializeField] private Transform leftHand;

        [Header("Fin Right Arm Rig Bones")]
        [SerializeField] private Transform rightUpperArm;
        [SerializeField] private Transform rightLowerArm;
        [SerializeField] private Transform rightHand;

        [Header("Default Meta VR Visuals To Keep Hidden")]
        [SerializeField] private Transform[] defaultVRHandRoots;

        [Header("IK & Reach Tuning")]
        [Range(0.75f, 0.995f)]
        [SerializeField] private float maxReachRatio = 0.96f;
        [SerializeField] private float positionSmoothSpeed = 18f;
        [SerializeField] private float rotationSmoothSpeed = 18f;
        [SerializeField] private float handlebarComfortRadius = 0.65f;
        [SerializeField] private bool clampToHandlebarRadius = true;

        [Header("Palm Orientation Offsets (Local Euler)")]
        [SerializeField] private Vector3 leftHandRotationOffset = new Vector3(0f, 0f, 90f);
        [SerializeField] private Vector3 rightHandRotationOffset = new Vector3(0f, 0f, -90f);

        private float _leftUpperLen;
        private float _leftLowerLen;
        private float _rightUpperLen;
        private float _rightLowerLen;

        private Vector3 _leftSmoothedTarget;
        private Vector3 _rightSmoothedTarget;
        private Quaternion _leftSmoothedRot;
        private Quaternion _rightSmoothedRot;
        private bool _initializedTargets;

        private Vector3 _lastLeftAnchorLocal;
        private Vector3 _lastRightAnchorLocal;
        private float _leftTrackingActivityTimer;
        private float _rightTrackingActivityTimer;

        private readonly List<Renderer> _hiddenDefaultRenderers = new List<Renderer>();

        private void Awake()
        {
            AutoResolveBonesIfMissing();
            CacheArmLengths();
            CacheAndHideDefaultVRRenderers();
        }

        private void Start()
        {
            InitializeSmoothedTargets();
        }

        private void LateUpdate()
        {
            // Keep Meta Interaction SDK from re-enabling default controller/hand visuals
            KeepDefaultVRRenderersHidden();

            if (!_initializedTargets)
            {
                InitializeSmoothedTargets();
            }

            float dt = Time.deltaTime;
            bool leftTracked = IsHandAnchorActivelyTracked(leftHandAnchor, OVRInput.Controller.LTouch, ref _lastLeftAnchorLocal, ref _leftTrackingActivityTimer, dt);
            bool rightTracked = IsHandAnchorActivelyTracked(rightHandAnchor, OVRInput.Controller.RTouch, ref _lastRightAnchorLocal, ref _rightTrackingActivityTimer, dt);

            UpdateArm(
                leftUpperArm, leftLowerArm, leftHand,
                _leftUpperLen, _leftLowerLen,
                leftTracked ? leftHandAnchor : leftHandlebarGrip,
                leftHandlebarGrip,
                leftHandRotationOffset,
                isLeft: true,
                ref _leftSmoothedTarget,
                ref _leftSmoothedRot,
                dt);

            UpdateArm(
                rightUpperArm, rightLowerArm, rightHand,
                _rightUpperLen, _rightLowerLen,
                rightTracked ? rightHandAnchor : rightHandlebarGrip,
                rightHandlebarGrip,
                rightHandRotationOffset,
                isLeft: false,
                ref _rightSmoothedTarget,
                ref _rightSmoothedRot,
                dt);
        }

        private void UpdateArm(
            Transform upperArm,
            Transform lowerArm,
            Transform hand,
            float upperLen,
            float lowerLen,
            Transform activeTarget,
            Transform fallbackGrip,
            Vector3 handRotOffsetEuler,
            bool isLeft,
            ref Vector3 smoothedPos,
            ref Quaternion smoothedRot,
            float dt)
        {
            if (upperArm == null || lowerArm == null || hand == null) return;
            if (activeTarget == null) activeTarget = fallbackGrip;
            if (activeTarget == null) return;

            Vector3 desiredPos = activeTarget.position;
            Quaternion desiredRot = activeTarget.rotation * Quaternion.Euler(handRotOffsetEuler);

            // Clamp within natural comfort radius around the handlebar grip when driving
            if (clampToHandlebarRadius && fallbackGrip != null && handlebarComfortRadius > 0.05f)
            {
                Vector3 fromGrip = desiredPos - fallbackGrip.position;
                if (fromGrip.magnitude > handlebarComfortRadius)
                {
                    desiredPos = fallbackGrip.position + fromGrip.normalized * handlebarComfortRadius;
                }
            }

            // Clamp within Fin's anatomical arm reach so bones never stretch or detach
            float maxReach = Mathf.Max(0.05f, (upperLen + lowerLen) * maxReachRatio);
            float minReach = Mathf.Max(0.05f, Mathf.Abs(upperLen - lowerLen) + 0.04f);
            Vector3 shoulderToTarget = desiredPos - upperArm.position;
            float dist = shoulderToTarget.magnitude;
            if (dist > maxReach)
            {
                desiredPos = upperArm.position + shoulderToTarget.normalized * maxReach;
            }
            else if (dist < minReach && dist > 0.0001f)
            {
                desiredPos = upperArm.position + shoulderToTarget.normalized * minReach;
            }

            float posT = 1f - Mathf.Exp(-positionSmoothSpeed * dt);
            float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * dt);
            smoothedPos = Vector3.Lerp(smoothedPos, desiredPos, posT);
            smoothedRot = Quaternion.Slerp(smoothedRot, desiredRot, rotT);

            // Natural elbow pole hint: slightly down, slightly back, and outward away from torso
            Vector3 sideDir = isLeft ? -transform.right : transform.right;
            Vector3 polePos = upperArm.position + (Vector3.down * 0.35f) + (sideDir * 0.25f) - (transform.forward * 0.15f);

            SolveTwoBoneIK(upperArm, lowerArm, hand, upperLen, lowerLen, smoothedPos, polePos);
            hand.rotation = smoothedRot;
        }

        /// <summary>
        /// Analytical Law-of-Cosines Two-Bone IK solver that rotates UpperArm and LowerArm
        /// smoothly to place Hand at targetPos with a natural elbow bend toward polePos.
        /// </summary>
        private static void SolveTwoBoneIK(
            Transform upper,
            Transform lower,
            Transform end,
            float upperLen,
            float lowerLen,
            Vector3 targetPos,
            Vector3 polePos)
        {
            Vector3 rootPos = upper.position;
            Vector3 toTarget = targetPos - rootPos;
            float targetDist = Mathf.Clamp(toTarget.magnitude, 0.001f, Mathf.Max(0.002f, upperLen + lowerLen - 0.001f));
            Vector3 targetDir = toTarget.normalized;

            // Compute bend plane normal from shoulder->target and shoulder->pole
            Vector3 toPole = polePos - rootPos;
            Vector3 bendNormal = Vector3.Cross(targetDir, toPole);
            if (bendNormal.sqrMagnitude < 0.0001f)
            {
                bendNormal = Vector3.Cross(targetDir, Vector3.up);
                if (bendNormal.sqrMagnitude < 0.0001f) bendNormal = Vector3.right;
            }
            bendNormal.Normalize();

            Vector3 bendDir = Vector3.Cross(bendNormal, targetDir).normalized;

            // Law of Cosines for shoulder angle
            float cosShoulder = Mathf.Clamp(
                (upperLen * upperLen + targetDist * targetDist - lowerLen * lowerLen) / (2f * upperLen * targetDist),
                -1f, 1f);
            float shoulderAngle = Mathf.Acos(cosShoulder);

            Vector3 desiredUpperDir = (targetDir * Mathf.Cos(shoulderAngle) + bendDir * Mathf.Sin(shoulderAngle)).normalized;
            Vector3 elbowPos = rootPos + desiredUpperDir * upperLen;
            Vector3 desiredLowerDir = (targetPos - elbowPos).normalized;

            // Rotate upper arm so its bone axis (upper -> lower) aligns with desiredUpperDir
            Vector3 currentUpperDir = (lower.position - upper.position).normalized;
            if (currentUpperDir.sqrMagnitude > 0.0001f)
            {
                upper.rotation = Quaternion.FromToRotation(currentUpperDir, desiredUpperDir) * upper.rotation;
            }

            // Rotate lower arm so its bone axis (lower -> end) aligns with desiredLowerDir
            Vector3 currentLowerDir = (end.position - lower.position).normalized;
            if (currentLowerDir.sqrMagnitude > 0.0001f)
            {
                lower.rotation = Quaternion.FromToRotation(currentLowerDir, desiredLowerDir) * lower.rotation;
            }
        }

        private static bool IsHandAnchorActivelyTracked(
            Transform anchor,
            OVRInput.Controller controller,
            ref Vector3 lastLocalPos,
            ref float activityTimer,
            float dt)
        {
            if (anchor == null) return false;

            bool ovrTracked = OVRInput.GetControllerPositionTracked(controller);
            Vector3 curLocal = anchor.localPosition;
            bool moved = (curLocal - lastLocalPos).sqrMagnitude > 0.000001f;
            lastLocalPos = curLocal;

            if (ovrTracked || (moved && curLocal.sqrMagnitude > 0.0001f))
            {
                activityTimer = 1.5f;
            }
            else if (activityTimer > 0f)
            {
                activityTimer -= dt;
            }

            return activityTimer > 0f;
        }

        private void InitializeSmoothedTargets()
        {
            _leftSmoothedTarget = leftHandlebarGrip != null ? leftHandlebarGrip.position : (leftHand != null ? leftHand.position : transform.position);
            _rightSmoothedTarget = rightHandlebarGrip != null ? rightHandlebarGrip.position : (rightHand != null ? rightHand.position : transform.position);
            _leftSmoothedRot = leftHand != null ? leftHand.rotation : Quaternion.identity;
            _rightSmoothedRot = rightHand != null ? rightHand.rotation : Quaternion.identity;

            if (leftHandAnchor != null) _lastLeftAnchorLocal = leftHandAnchor.localPosition;
            if (rightHandAnchor != null) _lastRightAnchorLocal = rightHandAnchor.localPosition;

            _initializedTargets = true;
        }

        private void CacheArmLengths()
        {
            if (leftUpperArm != null && leftLowerArm != null)
                _leftUpperLen = Mathf.Max(0.05f, Vector3.Distance(leftUpperArm.position, leftLowerArm.position));
            if (leftLowerArm != null && leftHand != null)
                _leftLowerLen = Mathf.Max(0.05f, Vector3.Distance(leftLowerArm.position, leftHand.position));

            if (rightUpperArm != null && rightLowerArm != null)
                _rightUpperLen = Mathf.Max(0.05f, Vector3.Distance(rightUpperArm.position, rightLowerArm.position));
            if (rightLowerArm != null && rightHand != null)
                _rightLowerLen = Mathf.Max(0.05f, Vector3.Distance(rightLowerArm.position, rightHand.position));
        }

        private void AutoResolveBonesIfMissing()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (leftUpperArm == null && t.name == "UpperArm_L") leftUpperArm = t;
                else if (leftLowerArm == null && t.name == "LowerArm_L") leftLowerArm = t;
                else if (leftHand == null && t.name == "Hand_L") leftHand = t;
                else if (rightUpperArm == null && t.name == "UpperArm_R") rightUpperArm = t;
                else if (rightLowerArm == null && t.name == "LowerArm_R") rightLowerArm = t;
                else if (rightHand == null && t.name == "Hand_R") rightHand = t;
            }
        }

        private void CacheAndHideDefaultVRRenderers()
        {
            _hiddenDefaultRenderers.Clear();
            if (defaultVRHandRoots == null) return;

            for (int i = 0; i < defaultVRHandRoots.Length; i++)
            {
                Transform root = defaultVRHandRoots[i];
                if (root == null) continue;

                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer rend = renderers[r];
                    if (rend is MeshRenderer || rend is SkinnedMeshRenderer)
                    {
                        rend.enabled = false;
                        _hiddenDefaultRenderers.Add(rend);
                    }
                }
            }
        }

        private void KeepDefaultVRRenderersHidden()
        {
            for (int i = 0; i < _hiddenDefaultRenderers.Count; i++)
            {
                Renderer rend = _hiddenDefaultRenderers[i];
                if (rend != null && rend.enabled)
                {
                    rend.enabled = false;
                }
            }
        }

        public void ConfigureReferences(
            Transform lAnchor,
            Transform rAnchor,
            Transform handlebar,
            Transform lGrip,
            Transform rGrip,
            Transform[] defaultRootsToHide)
        {
            leftHandAnchor = lAnchor;
            rightHandAnchor = rAnchor;
            handlebarAssembly = handlebar;
            leftHandlebarGrip = lGrip;
            rightHandlebarGrip = rGrip;
            defaultVRHandRoots = defaultRootsToHide;
            AutoResolveBonesIfMissing();
        }
    }
}

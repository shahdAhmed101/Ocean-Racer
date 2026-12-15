using System.Collections.Generic;
using OceanRacer.Audio;
using OceanRacer.Racing;
using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace OceanRacer.Vehicles
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerVespaController : MonoBehaviour
    {
        [Header("Waypoints (نقاط المسار)")]
        [SerializeField] private Transform waypointsParent;
        [SerializeField] private List<Transform> waypoints = new List<Transform>();
        [SerializeField] private float waypointReachDistance = 12f;
        [SerializeField] private bool loopTrack = false;

        [Header("Waypoint Guidance & Autopilot (اختياري)")]
        [SerializeField] private Transform guidanceArrow;
        [Tooltip("اتركيها مطفية (False) للتحكم اليدوي بالكيبورد أو دراعات الـ VR")]
        [SerializeField] private bool autoFollowWaypoints = false;

        [Header("Speed & Handling (Tunable)")]
        [SerializeField] private float maxSpeed = 20f;
        [SerializeField] private float acceleration = 18f;
        [SerializeField] private float brakingForce = 24f;
        [SerializeField] private float turnSpeed = 95f;
        [SerializeField] private float lateralGrip = 8.5f;
        [SerializeField] private float boostSpeed = 28f;
        [SerializeField] private float reverseMaxSpeed = 6f;

        [Header("Slope & Grounding")]
        [SerializeField] private float groundCheckDistance = 0.85f;
        [SerializeField] private LayerMask groundLayerMask = ~0;

        [Header("Visual Parts (Auto-Found)")]
        [SerializeField] private Transform handlebarAssembly;
        [SerializeField] private Transform wheelFront;
        [SerializeField] private Transform wheelRear;
        [SerializeField] private float wheelRadius = 0.23f;
        [SerializeField] private float maxHandlebarAngle = 24f;

        [Header("Live Debug Status (للمتابعة أثناء التشغيل)")]
        [SerializeField] private int currentWaypointIndex = 0;
        [SerializeField] private bool hasFinishedRace = false;
        [SerializeField] private bool isGroundedDebug;
        [SerializeField] private float currentForwardSpeedDebug;
        [SerializeField] private float throttleInputDebug;
        [SerializeField] private float steerInputDebug;

        private Rigidbody _rb;
        private VespaAudioController _audio;

        private float _throttleInput;
        private float _steerInput;
        private bool _brakeInput;
        private bool _boostInput;
        private float _currentSteerVisual;
        private Vector3 _groundNormal = Vector3.up;
        private bool _isGrounded;

        public int CurrentWaypointIndex => currentWaypointIndex;
        public bool HasFinishedRace => hasFinishedRace;
        public Transform CurrentWaypoint => (waypoints != null && currentWaypointIndex >= 0 && currentWaypointIndex < waypoints.Count)
            ? waypoints[currentWaypointIndex]
            : null;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _audio = GetComponent<VespaAudioController>();

            // إيقاف أي NavMeshAgent موجود بالخطأ على فيسبا اللاعب
            NavMeshAgent strayAgent = GetComponent<NavMeshAgent>();
            if (strayAgent != null && strayAgent.enabled)
            {
                strayAgent.enabled = false;
            }

            // إعدادات Rigidbody مستقرة للمنحدرات والـ VR
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.linearDamping = 0.05f;
            _rb.angularDamping = 2f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            IgnoreInternalChildCollisions();

            if (waypoints.Count == 0 && waypointsParent != null)
            {
                foreach (Transform child in waypointsParent)
                {
                    waypoints.Add(child);
                }
            }

            FindVisualParts();
        }

        private void IgnoreInternalChildCollisions()
        {
            Collider[] allColliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i].isTrigger) continue;
                for (int j = i + 1; j < allColliders.Length; j++)
                {
                    if (!allColliders[j].isTrigger)
                    {
                        Physics.IgnoreCollision(allColliders[i], allColliders[j], true);
                    }
                }
            }
        }

        private void FindVisualParts()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in children)
            {
                if (handlebarAssembly == null && t.name.Contains("Handlebar")) handlebarAssembly = t;
                if (wheelFront == null && t.name.Contains("Wheel_Front")) wheelFront = t;
                if (wheelRear == null && t.name.Contains("Wheel_Rear")) wheelRear = t;
            }
        }

        private void Update()
        {
            UpdateWaypointProgress();
            UpdateGuidanceArrow(Time.deltaTime);

            // Only accept driving input once countdown finishes (GO!) and race is still active
            if (!CanDriveNow())
            {
                _throttleInput = 0f;
                _steerInput = 0f;
                _brakeInput = false;
                _boostInput = false;
                throttleInputDebug = 0f;
                steerInputDebug = 0f;
                UpdateVisuals(Time.deltaTime);
                return;
            }

            if (autoFollowWaypoints)
            {
                ComputeAutopilotInputs();
            }
            else
            {
                ReadInputs();
            }

            throttleInputDebug = _throttleInput;
            steerInputDebug = _steerInput;

            UpdateVisuals(Time.deltaTime);
        }

        private bool CanDriveNow()
        {
            Track1RaceManager raceMgr = Track1RaceManager.Instance;
            if (raceMgr != null)
            {
                return raceMgr.CurrentState == Track1RaceState.Racing;
            }
            return !hasFinishedRace;
        }

        public void ResetRaceProgress()
        {
            hasFinishedRace = false;
            currentWaypointIndex = 0;
            _throttleInput = 0f;
            _steerInput = 0f;
            _brakeInput = false;
            _boostInput = false;
        }

        private void FixedUpdate()
        {
            CheckGround();
            isGroundedDebug = _isGrounded;
            ApplyDrivingPhysics(Time.fixedDeltaTime);
        }

        private void UpdateWaypointProgress()
        {
            if (waypoints == null || waypoints.Count == 0 || hasFinishedRace) return;

            Transform targetWp = waypoints[currentWaypointIndex];
            if (targetWp == null) return;

            Vector3 flatPos = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 flatTarget = new Vector3(targetWp.position.x, 0f, targetWp.position.z);

            if (Vector3.Distance(flatPos, flatTarget) <= waypointReachDistance)
            {
                bool isLast = (currentWaypointIndex == waypoints.Count - 1) && !loopTrack;
                if (isLast)
                {
                    hasFinishedRace = true;
                    Debug.Log($"[{gameObject.name}] اللاعب وصل لخط النهاية!");
                    return;
                }

                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Count;
            }
        }

        private void UpdateGuidanceArrow(float dt)
        {
            if (guidanceArrow == null || CurrentWaypoint == null) return;

            Vector3 dirToWp = CurrentWaypoint.position - guidanceArrow.position;
            dirToWp.y = 0f;

            if (dirToWp.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dirToWp.normalized);
                guidanceArrow.rotation = Quaternion.Slerp(guidanceArrow.rotation, targetRot, 8f * dt);
            }
        }

        private void ComputeAutopilotInputs()
        {
            if (CurrentWaypoint == null || hasFinishedRace)
            {
                _throttleInput = 0f;
                _steerInput = 0f;
                _brakeInput = true;
                _boostInput = false;
                return;
            }

            Vector3 toTarget = CurrentWaypoint.position - transform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude > 0.01f)
            {
                float signedAngle = Vector3.SignedAngle(transform.forward, toTarget.normalized, Vector3.up);
                _steerInput = Mathf.Clamp(signedAngle / 35f, -1f, 1f);
                _throttleInput = Mathf.Abs(signedAngle) > 70f ? 0.45f : 1f;
            }
            else
            {
                _steerInput = 0f;
                _throttleInput = 0f;
            }

            _brakeInput = false;
            _boostInput = false;
        }

        private void ReadInputs()
        {
            float kbThrottle = 0f;
            float kbSteer = 0f;
            bool kbBoost = false;

            // 1A. دعم نظام الإدخال الجديد في Unity 6 (New Input System)
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) kbThrottle += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) kbThrottle -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kbSteer += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kbSteer -= 1f;
                kbBoost = Keyboard.current.spaceKey.isPressed;
            }
#endif

            // 1B. دعم نظام الإدخال القديم (Legacy Input Manager)
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Mathf.Approximately(kbThrottle, 0f))
            {
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) kbThrottle += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) kbThrottle -= 1f;
            }
            if (Mathf.Approximately(kbSteer, 0f))
            {
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) kbSteer += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) kbSteer -= 1f;
            }
            kbBoost = kbBoost || Input.GetKey(KeyCode.Space);
#endif

            // 2. Meta Quest / Meta XR Simulator VR Controller Input (OVRInput)
            // ملاحظة: عند تحديد RTouch أو LTouch نستخدم Primary دائمًا وليس Secondary
            Vector2 leftStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            Vector2 leftTouchStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
            if (leftTouchStick.sqrMagnitude > leftStick.sqrMagnitude) leftStick = leftTouchStick;

            Vector2 rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
            Vector2 rightTouchStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.RTouch);
            if (rightTouchStick.sqrMagnitude > rightStick.sqrMagnitude) rightStick = rightTouchStick;

            float rightTrigger = Mathf.Max(
                OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger),
                OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.RTouch));

            float leftTrigger = Mathf.Max(
                OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger),
                OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.LTouch));

            bool vrBoost = OVRInput.Get(OVRInput.Button.One)
                || OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch)
                || OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger) > 0.6f
                || OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.RTouch) > 0.6f
                || OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.LTouch) > 0.6f;

            // VR throttle: Right Index Trigger (accelerate), Left Index Trigger (brake/reverse), or either Thumbstick Y
            float vrStickY = Mathf.Abs(leftStick.y) >= Mathf.Abs(rightStick.y) ? leftStick.y : rightStick.y;
            float vrThrottle = rightTrigger > 0.05f ? rightTrigger : vrStickY;
            if (leftTrigger > 0.05f) vrThrottle -= leftTrigger;

            // VR steering: whichever thumbstick X has greater deflection
            float vrSteer = Mathf.Abs(leftStick.x) >= Mathf.Abs(rightStick.x) ? leftStick.x : rightStick.x;

            const float vrDeadzone = 0.08f;
            float cleanVrThrottle = Mathf.Abs(vrThrottle) > vrDeadzone ? Mathf.Clamp(vrThrottle, -1f, 1f) : 0f;
            float cleanVrSteer = Mathf.Abs(vrSteer) > vrDeadzone ? Mathf.Clamp(vrSteer, -1f, 1f) : 0f;

            // Combine VR and Keyboard seamlessly so BOTH work simultaneously without switching focus
            _throttleInput = Mathf.Clamp(cleanVrThrottle + kbThrottle, -1f, 1f);
            _steerInput = Mathf.Clamp(cleanVrSteer + kbSteer, -1f, 1f);
            _boostInput = vrBoost || kbBoost;
            _brakeInput = leftTrigger > 0.25f || (_throttleInput < -0.1f && Vector3.Dot(_rb.linearVelocity, transform.forward) > 1.5f);

            if (_brakeInput && _audio != null)
            {
                _audio.TriggerBrakeSqueal();
            }
        }

        private void CheckGround()
        {
            Vector3 origin = transform.position + Vector3.up * 0.45f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundCheckDistance + 0.45f, groundLayerMask, QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            bool foundGround = false;
            Vector3 bestNormal = Vector3.up;

            for (int i = 0; i < hits.Length; i++)
            {
                // تجاهل الفيسبا وأي أوبجكت طفل بداخلها
                if (hits[i].collider.transform.IsChildOf(transform)) continue;

                if (hits[i].normal.y > 0.35f && hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    bestNormal = hits[i].normal;
                    foundGround = true;
                }
            }

            _isGrounded = foundGround;
            _groundNormal = bestNormal;
        }

        private void ApplyDrivingPhysics(float dt)
        {
            _rb.WakeUp();

            Vector3 vel = _rb.linearVelocity;
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;

            Vector3 slopeForward = Vector3.ProjectOnPlane(transform.forward, _groundNormal).normalized;
            if (slopeForward.sqrMagnitude < 0.01f) slopeForward = flatForward;

            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            float forwardSpeed = Vector3.Dot(vel, slopeForward);
            float sidewaysSpeed = Vector3.Dot(vel, flatRight);

            float currentMax = _boostInput ? boostSpeed : maxSpeed;

            if (_throttleInput > 0.05f)
            {
                float accel = _boostInput ? acceleration * 1.45f : acceleration;
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, currentMax * _throttleInput, accel * dt);
            }
            else if (_throttleInput < -0.05f)
            {
                if (forwardSpeed > 0.5f)
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, brakingForce * dt);
                }
                else
                {
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, -reverseMaxSpeed * Mathf.Abs(_throttleInput), acceleration * 0.8f * dt);
                }
            }
            else
            {
                forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 3.5f * dt);
            }

            sidewaysSpeed = Mathf.MoveTowards(sidewaysSpeed, 0f, lateralGrip * Mathf.Max(1f, Mathf.Abs(sidewaysSpeed)) * dt);
            currentForwardSpeedDebug = forwardSpeed;

            Vector3 targetVel = slopeForward * forwardSpeed + flatRight * sidewaysSpeed;
            targetVel.y = _isGrounded ? Mathf.Max(vel.y, slopeForward.y * forwardSpeed) : vel.y;

            _rb.linearVelocity = targetVel;

            // الدوران فقط أثناء الحركة الفعلية للأمام أو الخلف
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2.5f);
            float reverseSign = forwardSpeed >= -0.1f ? 1f : -1f;
            float yawDelta = _steerInput * turnSpeed * speedFactor * reverseSign * dt;

            if (Mathf.Abs(yawDelta) > 0.0001f)
            {
                Quaternion nextRot = _rb.rotation * Quaternion.Euler(0f, yawDelta, 0f);
                _rb.MoveRotation(nextRot);
            }
        }

        private void UpdateVisuals(float dt)
        {
            _currentSteerVisual = Mathf.Lerp(_currentSteerVisual, _steerInput * maxHandlebarAngle, 10f * dt);
            if (handlebarAssembly != null)
            {
                Vector3 e = handlebarAssembly.localEulerAngles;
                handlebarAssembly.localRotation = Quaternion.Euler(e.x, _currentSteerVisual, e.z);
            }

            float fwdSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            if (wheelRadius > 0.01f && Mathf.Abs(fwdSpeed) > 0.01f)
            {
                float spinDeg = (fwdSpeed / wheelRadius) * Mathf.Rad2Deg * dt;
                if (wheelFront != null) wheelFront.Rotate(Vector3.right, spinDeg, Space.Self);
                if (wheelRear != null) wheelRear.Rotate(Vector3.right, spinDeg, Space.Self);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude > 2.2f)
            {
                Track1AudioManager audio = Track1AudioManager.Instance;
                if (audio != null && audio.obstacleBump != null)
                {
                    audio.PlayOneShot3D(audio.obstacleBump, collision.GetContact(0).point);
                }
            }
        }
    }
}

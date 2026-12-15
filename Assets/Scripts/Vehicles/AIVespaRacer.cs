using UnityEngine;

namespace OceanRacer.Vehicles
{
    /// <summary>
    /// Lightweight, VR-friendly AI waypoint follower for VEH-004 AI Opponent Vespa.
    /// Provides smooth steering, subtle body banking into turns, and speed-synced wheel rotation
    /// with Rigidbody interpolation for jitter-free Quest 3 / PC VR rendering.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class AIVespaRacer : MonoBehaviour
    {
        [Header("Track Waypoints")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private bool loopTrack = false;
        [SerializeField] private float waypointReachRadius = 5.5f;

        [Header("Speed & Steering")]
        [SerializeField] private float cruiseSpeed = 9.0f;
        [SerializeField] private float acceleration = 4.5f;
        [SerializeField] private float turnSpeedDegPerSec = 75f;
        [SerializeField] private float maxHandlebarAngle = 24f;
        [SerializeField] private float maxBankAngle = 11f;
        [SerializeField] private float bankSmoothSpeed = 6f;

        [Header("Animated Parts")]
        [SerializeField] private Transform handlebarAssembly;
        [SerializeField] private Transform wheelFront;
        [SerializeField] private Transform wheelRear;
        [SerializeField] private float wheelRadius = 0.24f;

        private Rigidbody _rb;
        private int _currentWaypointIndex;
        private float _currentSpeed;
        private float _currentSteerAngle;
        private float _currentBankAngle;
        private bool _raceFinished;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (handlebarAssembly == null) handlebarAssembly = transform.Find("Handlebar_Assembly");
            if (wheelFront == null && handlebarAssembly != null) wheelFront = handlebarAssembly.Find("Wheel_Front");
            if (wheelRear == null) wheelRear = transform.Find("Wheel_Rear");
        }

        private void FixedUpdate()
        {
            if (waypoints == null || waypoints.Length == 0 || _raceFinished)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, acceleration * Time.fixedDeltaTime);
                UpdateWheelAndHandlebarVisuals(0f, Time.fixedDeltaTime);
                return;
            }

            Transform target = waypoints[_currentWaypointIndex];
            if (target == null) return;

            Vector3 toTarget = target.position - _rb.position;
            Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);

            if (flatToTarget.sqrMagnitude <= waypointReachRadius * waypointReachRadius)
            {
                _currentWaypointIndex++;
                if (_currentWaypointIndex >= waypoints.Length)
                {
                    if (loopTrack)
                    {
                        _currentWaypointIndex = 0;
                    }
                    else
                    {
                        _raceFinished = true;
                        return;
                    }
                }
                target = waypoints[_currentWaypointIndex];
                if (target == null) return;
                toTarget = target.position - _rb.position;
                flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
            }

            // Smooth yaw steering toward next waypoint
            Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            Vector3 desiredDir = flatToTarget.normalized;
            float signedAngle = Vector3.SignedAngle(flatForward, desiredDir, Vector3.up);

            // Ease speed slightly through sharper turns
            float cornerFactor = Mathf.Clamp01(Mathf.Abs(signedAngle) / 50f);
            float targetSpeed = Mathf.Lerp(cruiseSpeed, cruiseSpeed * 0.68f, cornerFactor);
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * Time.fixedDeltaTime);

            float yawDelta = Mathf.Clamp(signedAngle, -turnSpeedDegPerSec * Time.fixedDeltaTime, turnSpeedDegPerSec * Time.fixedDeltaTime);
            Quaternion currentFlatRot = Quaternion.LookRotation(flatForward, Vector3.up);
            Quaternion nextYawRot = currentFlatRot * Quaternion.Euler(0f, yawDelta, 0f);

            // Subtle VR-comfortable banking into turns
            float targetBank = Mathf.Clamp(-signedAngle * 0.35f, -maxBankAngle, maxBankAngle);
            _currentBankAngle = Mathf.Lerp(_currentBankAngle, targetBank, bankSmoothSpeed * Time.fixedDeltaTime);

            // Follow gentle track elevation smoothly
            Vector3 forwardStep = nextYawRot * Vector3.forward * (_currentSpeed * Time.fixedDeltaTime);
            Vector3 nextPos = _rb.position + forwardStep;
            nextPos.y = Mathf.Lerp(_rb.position.y, target.position.y, 4f * Time.fixedDeltaTime);

            Quaternion finalRot = nextYawRot * Quaternion.Euler(0f, 0f, _currentBankAngle);
            _rb.MovePosition(nextPos);
            _rb.MoveRotation(finalRot);

            UpdateWheelAndHandlebarVisuals(signedAngle, Time.fixedDeltaTime);
        }

        private void UpdateWheelAndHandlebarVisuals(float signedTurnAngle, float dt)
        {
            // Handlebar steering pivot on local Y
            float targetSteer = Mathf.Clamp(signedTurnAngle * 0.6f, -maxHandlebarAngle, maxHandlebarAngle);
            _currentSteerAngle = Mathf.Lerp(_currentSteerAngle, targetSteer, 8f * dt);
            if (handlebarAssembly != null)
            {
                Vector3 e = handlebarAssembly.localEulerAngles;
                handlebarAssembly.localRotation = Quaternion.Euler(e.x, _currentSteerAngle, e.z);
            }

            // Spin front & rear wheels on local X synced to linear velocity
            if (wheelRadius > 0.01f && _currentSpeed > 0.001f)
            {
                float spinDeg = (_currentSpeed / wheelRadius) * Mathf.Rad2Deg * dt;
                if (wheelFront != null) wheelFront.Rotate(Vector3.right, spinDeg, Space.Self);
                if (wheelRear != null) wheelRear.Rotate(Vector3.right, spinDeg, Space.Self);
            }
        }

        public void ConfigureParts(Transform handlebar, Transform frontWheel, Transform rearWheel)
        {
            handlebarAssembly = handlebar;
            wheelFront = frontWheel;
            wheelRear = rearWheel;
        }

        public void SetWaypoints(Transform[] newWaypoints, bool loop = false)
        {
            waypoints = newWaypoints;
            loopTrack = loop;
            _currentWaypointIndex = 0;
            _raceFinished = false;
        }
    }
}

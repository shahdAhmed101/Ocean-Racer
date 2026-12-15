using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Rigidbody))]
public class VesbaAIBoat : MonoBehaviour
{
    [Header("Waypoints (اختر طريقة واحدة من الاثنين)")]
    [Tooltip("اسحب هنا الـ Object الأب اللي جواه كل الـ Waypoints بالترتيب")]
    public Transform waypointsParent;
    [Tooltip("أو اسحب الـ Waypoints هنا يدوي بالترتيب لحد خط النهاية")]
    public List<Transform> waypoints = new List<Transform>();

    [Header("Track & Lane Settings (توزيع الفيسبات بعرض الطريق)")]
    public bool loopTrack = false;
    public float waypointReachDistance = 10f;
    public float finishStopDistance = 3f;
    [Tooltip("حارة يدوية: رقم سالب = شمال الطريق | رقم موجب = يمين الطريق | 0 = توزيع تلقائي")]
    public float laneOffset = 0f;
    [Tooltip("لو Lane Offset = 0، يوزع الفيسبات تلقائياً بعرض الطريق بدل ما يمشوا ورا بعض")]
    public bool autoSpreadIfZero = true;
    public float maxAutoSpread = 4.5f;
    public bool changeLaneAtWaypoints = true;

    [Header("Control This Boat (تحكم مستقل لكل فيسبا)")]
    public bool canMove = false;
    public float startDelay = 0f;

    [Header("Movement Settings")]
    [Tooltip("False = الأفضل للتراك المائل (يتبع التضاريس والسور بدون تحشّر) | True = حركة فيزيائية")]
    public bool usePhysicsMovement = false;
    public float maxSpeed = 18f;
    public float acceleration = 25f;
    public float turnSpeed = 5f;
    [Range(0f, 1f)]
    public float waterGrip = 0.85f;

    [Header("Status (للمتابعة أثناء التشغيل)")]
    public int currentWaypointIndex = 0;
    public bool hasFinishedRace = false;

    public event System.Action<VesbaAIBoat> OnBoatFinished;

    private NavMeshAgent agent;
    private Rigidbody rb;
    private Vector3 currentTargetPosition;
    private float activeLaneOffset;
    private float delayTimer;
    private bool lastPhysicsMode;
    private Vector3 initialStartPos;
    private Quaternion initialStartRot;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        rb = GetComponent<Rigidbody>();
        initialStartPos = transform.position;
        initialStartRot = transform.rotation;

        if (waypoints.Count == 0 && waypointsParent != null)
        {
            foreach (Transform child in waypointsParent)
            {
                waypoints.Add(child);
            }
        }

        ApplyMovementMode();
    }

    private void Start()
    {
        delayTimer = startDelay;
        PickLaneOffset();

        if (waypoints.Count == 0)
        {
            Debug.LogError($"[{gameObject.name}] مفيش Waypoints مربوطة! اسحبها في خانة Waypoints أو Waypoints Parent.");
            return;
        }

        ApplyMovementMode();
        SnapAgentToNavMesh();

        if (canMove && delayTimer <= 0f)
        {
            SetCurrentWaypointTarget();
        }
    }

    private void PickLaneOffset()
    {
        if (Mathf.Abs(laneOffset) > 0.01f)
        {
            activeLaneOffset = laneOffset;
        }
        else if (autoSpreadIfZero)
        {
            activeLaneOffset = Random.Range(-maxAutoSpread, maxAutoSpread);
        }
        else
        {
            activeLaneOffset = 0f;
        }
    }

    private void ApplyMovementMode()
    {
        lastPhysicsMode = usePhysicsMovement;

        agent.autoBraking = false;
        agent.stoppingDistance = 0f;

        if (usePhysicsMovement)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;

            rb.isKinematic = false;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotationX |
                             RigidbodyConstraints.FreezeRotationZ;
        }
        else
        {
            agent.updatePosition = true;
            agent.updateRotation = true;

            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    private void SnapAgentToNavMesh()
    {
        if (!agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 20f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                Debug.LogError($"[{gameObject.name}] الفيسبا بعيدة عن الـ NavMeshSurface الأزرق! تأكد من عمل Bake ووضع الفيسبا فوق التراك.");
            }
        }
    }

    private void Update()
    {
        if (usePhysicsMovement != lastPhysicsMode)
        {
            ApplyMovementMode();
        }

        if (waypoints.Count == 0) return;

        agent.speed = maxSpeed;
        agent.acceleration = acceleration;
        agent.angularSpeed = turnSpeed * 35f;

        if (!canMove || hasFinishedRace)
        {
            StopMovement();
            return;
        }

        if (delayTimer > 0f)
        {
            delayTimer -= Time.deltaTime;
            if (delayTimer <= 0f)
            {
                SetCurrentWaypointTarget();
            }
            return;
        }

        if (agent.isOnNavMesh)
        {
            if (agent.isStopped || (!agent.hasPath && !agent.pathPending))
            {
                agent.isStopped = false;
                SetCurrentWaypointTarget();
            }

            if (usePhysicsMovement)
            {
                agent.nextPosition = transform.position;
                if (Vector3.Distance(agent.nextPosition, transform.position) > 4f)
                {
                    agent.Warp(transform.position);
                    SetCurrentWaypointTarget();
                }
            }
        }

        CheckWaypointProgress();
    }

    private void FixedUpdate()
    {
        if (!usePhysicsMovement || !canMove || hasFinishedRace || delayTimer > 0f || waypoints.Count == 0)
            return;

        if (rb.isKinematic)
        {
            rb.isKinematic = false;
        }

        MoveWithPhysics();
    }

    private void MoveWithPhysics()
    {
        if (rb.isKinematic) return;

        rb.WakeUp();

        Vector3 desiredDir = Vector3.zero;

        if (agent.isOnNavMesh && agent.hasPath)
        {
            desiredDir = agent.desiredVelocity;
            desiredDir.y = 0f;

            if (desiredDir.sqrMagnitude < 0.1f)
            {
                desiredDir = agent.steeringTarget - transform.position;
                desiredDir.y = 0f;
            }
        }

        if (desiredDir.sqrMagnitude < 0.1f)
        {
            desiredDir = currentTargetPosition - transform.position;
            desiredDir.y = 0f;
        }

        if (desiredDir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(desiredDir.normalized);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, turnSpeed * Time.fixedDeltaTime));
            rb.AddForce(transform.forward * acceleration, ForceMode.Acceleration);
        }

#if UNITY_6000_0_OR_NEWER
        Vector3 vel = rb.linearVelocity;
#else
        Vector3 vel = rb.velocity;
#endif
        float verticalVel = vel.y;
        vel.y = 0f;

        Vector3 forwardVel = transform.forward * Vector3.Dot(vel, transform.forward);
        Vector3 sideVel = transform.right * Vector3.Dot(vel, transform.right);
        vel = forwardVel + sideVel * (1f - waterGrip);

        if (vel.magnitude > maxSpeed)
        {
            vel = vel.normalized * maxSpeed;
        }

        vel.y = verticalVel;

#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = vel;
#else
        rb.velocity = vel;
#endif
    }

    private void CheckWaypointProgress()
    {
        bool isLastWaypoint = (currentWaypointIndex == waypoints.Count - 1) && !loopTrack;
        float checkDistance = isLastWaypoint ? finishStopDistance : waypointReachDistance;

        Vector3 flatPos = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTarget = new Vector3(currentTargetPosition.x, 0f, currentTargetPosition.z);

        if (Vector3.Distance(flatPos, flatTarget) <= checkDistance)
        {
            if (isLastWaypoint)
            {
                hasFinishedRace = true;
                StopBoat();
                Debug.Log($"[{gameObject.name}] وصلت لخط النهاية!");
                OnBoatFinished?.Invoke(this);
                return;
            }

            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Count;

            if (changeLaneAtWaypoints && Mathf.Abs(laneOffset) <= 0.01f && autoSpreadIfZero)
            {
                activeLaneOffset = Random.Range(-maxAutoSpread, maxAutoSpread);
            }

            SetCurrentWaypointTarget();
        }
    }

    private void SetCurrentWaypointTarget()
    {
        if (waypoints.Count == 0 || waypoints[currentWaypointIndex] == null) return;

        Transform wp = waypoints[currentWaypointIndex];

        // حساب اتجاه الطريق الفعلي لتحديد يمين وشمال الحارة بدقة
        Vector3 roadDir;
        if (currentWaypointIndex > 0 && waypoints[currentWaypointIndex - 1] != null)
        {
            roadDir = wp.position - waypoints[currentWaypointIndex - 1].position;
        }
        else if (waypoints.Count > 1 && waypoints[1] != null)
        {
            roadDir = waypoints[1].position - wp.position;
        }
        else
        {
            roadDir = wp.forward;
        }

        roadDir.y = 0f;
        Vector3 roadRight = roadDir.sqrMagnitude > 0.01f
            ? Vector3.Cross(Vector3.up, roadDir.normalized)
            : wp.right;

        Vector3 rawTarget = wp.position + (roadRight * activeLaneOffset);

        if (NavMesh.SamplePosition(rawTarget, out NavMeshHit hit, 15f, NavMesh.AllAreas))
        {
            currentTargetPosition = hit.position;
        }
        else
        {
            currentTargetPosition = wp.position;
        }

        bool isLastWaypoint = (currentWaypointIndex == waypoints.Count - 1) && !loopTrack;
        agent.autoBraking = isLastWaypoint;
        agent.stoppingDistance = isLastWaypoint ? finishStopDistance : 0f;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.SetDestination(currentTargetPosition);
        }
    }

    private void StopMovement()
    {
        if (agent.isOnNavMesh && !agent.isStopped)
        {
            agent.isStopped = true;
        }

        if (usePhysicsMovement && !rb.isKinematic)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, Vector3.zero, Time.deltaTime * 4f);
#else
            rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime * 4f);
#endif
        }
    }

    public void StartBoat()
    {
        hasFinishedRace = false;
        canMove = true;
        delayTimer = startDelay;
        PickLaneOffset();
        ApplyMovementMode();
        if (delayTimer <= 0f)
        {
            SetCurrentWaypointTarget();
        }
    }

    public void ResetBoat()
    {
        StopBoat();
        hasFinishedRace = false;
        currentWaypointIndex = 0;
        delayTimer = startDelay;

        if (agent != null && agent.isOnNavMesh)
        {
            agent.Warp(initialStartPos);
        }
        else
        {
            transform.position = initialStartPos;
        }
        transform.rotation = initialStartRot;

        if (rb != null && !rb.isKinematic)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif
            rb.angularVelocity = Vector3.zero;
        }
    }

    public void StopBoat()
    {
        canMove = false;
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (waypoints == null || waypoints.Count == 0) return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Count; i++)
        {
            if (waypoints[i] == null) continue;
            Gizmos.DrawSphere(waypoints[i].position, 0.8f);
            if (i + 1 < waypoints.Count && waypoints[i + 1] != null)
            {
                Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
            }
        }

        if (Application.isPlaying)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(currentTargetPosition, 1f);
        }
    }
}

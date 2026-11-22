using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class FormationFollower : MonoBehaviour
{
    [SerializeField] private Transform leader;

    [Tooltip("Position relative to the leader: X right, Y up, Z forward.")]
    [SerializeField] private Vector3 formationOffset = new Vector3(0f, 0f, -3f);

    [SerializeField, Min(0.01f)] private float repathInterval = 0.15f;
    [SerializeField, Min(0.01f)] private float navMeshSearchRadius = 2f;
    [SerializeField, Min(0.01f)] private float destinationUpdateDistance = 0.25f;

    [Tooltip("Match the leader's facing direction after coming to a stop.")]
    [SerializeField] private bool matchLeaderRotation = true;
    [SerializeField, Min(0f)] private float rotationSpeed = 360f;

    private NavMeshAgent agent;
    private bool originalUpdateRotation;
    private float nextRepathTime;
    private Vector3 lastDestination;
    private bool hasDestination;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void OnEnable()
    {
        originalUpdateRotation = agent.updateRotation;
        hasDestination = false;
        nextRepathTime = 0f;
    }

    private void OnDisable()
    {
        agent.updateRotation = originalUpdateRotation;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }
    }

    private void LateUpdate()
    {
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            hasDestination = false;
            nextRepathTime = 0f;
            return;
        }

        if (leader == null || leader.IsChildOf(transform))
        {
            agent.isStopped = true;
            hasDestination = false;
            nextRepathTime = 0f;
            return;
        }

        agent.updateRotation = false;
        UpdateFacing();

        if (agent.isOnOffMeshLink)
        {
            agent.isStopped = false;
            return;
        }

        if (Time.time < nextRepathTime)
        {
            return;
        }

        nextRepathTime = Time.time + repathInterval;
        Vector3 slotPosition = leader.position + leader.rotation * formationOffset;
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        if (!NavMesh.SamplePosition(slotPosition, out NavMeshHit hit, navMeshSearchRadius, filter))
        {
            agent.isStopped = true;
            hasDestination = false;
            return;
        }

        if (hasDestination && !agent.isPathStale
            && (hit.position - lastDestination).sqrMagnitude
                < destinationUpdateDistance * destinationUpdateDistance)
        {
            return;
        }

        hasDestination = agent.SetDestination(hit.position);
        lastDestination = hit.position;
        agent.isStopped = !hasDestination;
    }

    private void UpdateFacing()
    {
        Vector3 direction = Vector3.ProjectOnPlane(agent.velocity, Vector3.up);
        if (direction.sqrMagnitude < 0.01f)
        {
            if (!matchLeaderRotation || agent.pathPending
                || (agent.hasPath && agent.remainingDistance > agent.stoppingDistance))
            {
                return;
            }

            direction = Vector3.ProjectOnPlane(leader.forward, Vector3.up);
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
        Quaternion easedRotation = Quaternion.Slerp(transform.rotation, targetRotation, blend);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, easedRotation, rotationSpeed * Time.deltaTime);
    }
}

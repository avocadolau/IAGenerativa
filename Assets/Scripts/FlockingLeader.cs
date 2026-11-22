using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class FlockingLeader : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;
    [SerializeField, Min(0.1f)] private float navMeshSearchRadius = 1.5f;
    [SerializeField] private Transform insectVisual;

    private enum Status { Failure, Running, Success }
    private delegate Status Node();

    private NavMeshAgent agent;
    private Node root;
    private float nextRepathTime;
    private bool following;
    private Vector3 lastDestination;
    private Vector3 hoverPosition;

    private NavMeshQueryFilter Filter => new NavMeshQueryFilter
    {
        agentTypeID = agent.agentTypeID,
        areaMask = agent.areaMask
    };

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        root = Selector(Sequence(HasTarget, FollowTarget), Wait);
        if (insectVisual != null)
        {
            hoverPosition = insectVisual.localPosition;
        }
    }

    private void OnEnable()
    {
        following = false;
        nextRepathTime = 0f;
    }

    private void Start()
    {
        if (agent.isActiveAndEnabled && !agent.isOnNavMesh
            && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSearchRadius, Filter))
        {
            agent.Warp(hit.position);
        }
    }

    private void Update()
    {
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            root();
        }
    }

    private void OnDisable()
    {
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }
    }

    private void LateUpdate()
    {
        if (insectVisual != null)
        {
            float heightOffset = Mathf.Sin(Time.time * 6f) * 0.18f;
            insectVisual.localPosition = hoverPosition + Vector3.up * heightOffset;
        }
    }

    private Status HasTarget()
    {
        return target != null && target.gameObject.activeInHierarchy && !target.IsChildOf(transform)
            ? Status.Success
            : Status.Failure;
    }

    private Status FollowTarget()
    {
        if (agent.isOnOffMeshLink)
        {
            agent.isStopped = false;
            return Status.Running;
        }

        if (Time.time < nextRepathTime)
        {
            return following ? Status.Running : Status.Failure;
        }

        nextRepathTime = Time.time + repathInterval;
        if (!NavMesh.SamplePosition(target.position, out NavMeshHit hit, navMeshSearchRadius, Filter))
        {
            return Status.Failure;
        }

        bool destinationChanged = (hit.position - lastDestination).sqrMagnitude > 0.04f;
        if (!following || destinationChanged || agent.isPathStale
            || (!agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete))
        {
            if (!agent.SetDestination(hit.position))
            {
                return Status.Failure;
            }

            lastDestination = hit.position;
        }

        agent.isStopped = false;
        following = true;
        return Status.Running;
    }

    private Status Wait()
    {
        agent.isStopped = true;
        following = false;
        return Status.Running;
    }

    private static Node Sequence(params Node[] children)
    {
        return () =>
        {
            foreach (Node child in children)
            {
                Status result = child();
                if (result != Status.Success)
                {
                    return result;
                }
            }

            return Status.Success;
        };
    }

    private static Node Selector(params Node[] children)
    {
        return () =>
        {
            foreach (Node child in children)
            {
                Status result = child();
                if (result != Status.Failure)
                {
                    return result;
                }
            }

            return Status.Failure;
        };
    }
}

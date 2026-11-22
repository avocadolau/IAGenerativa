using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class FlockManager : MonoBehaviour
{
    [SerializeField] private NavMeshObstacle insectPrefab;
    [SerializeField, Range(1, 64)] private int insectCount = 18;
    [SerializeField] private Vector3 flightOffset = new Vector3(0f, -0.35f, 0f);
    [SerializeField, Min(0.5f)] private float flightRadius = 2.4f;

    [Header("Flocking")]
    [SerializeField, Min(0.1f)] private float neighbourRadius = 0.95f;
    [SerializeField, Min(0.1f)] private float minSpeed = 3f;
    [SerializeField, Min(0.1f)] private float maxSpeed = 6.5f;
    [SerializeField, Min(0.1f)] private float rotationSpeed = 10.5f;

    private const float MaxHeightOffset = 0.85f;
    private const float MinRuleInterval = 0.16f;
    private const float MaxRuleInterval = 0.38f;

    private Transform[] insects;
    private Vector3[] positions;
    private Vector3[] directions;
    private Vector3[] desiredVelocities;
    private float[] nextRuleTimes;
    private (float phase, float frequency, float amplitude)[] heightMotion;

    private Vector3 FlightCenter => transform.position + transform.rotation * flightOffset;

    private void OnEnable()
    {
        if (insectPrefab == null)
        {
            return;
        }

        insects = new Transform[insectCount];
        positions = new Vector3[insectCount];
        directions = new Vector3[insectCount];
        desiredVelocities = new Vector3[insectCount];
        nextRuleTimes = new float[insectCount];
        heightMotion = new (float phase, float frequency, float amplitude)[insectCount];

        for (int i = 0; i < insects.Length; i++)
        {
            Vector2 offset = Random.insideUnitCircle * flightRadius * 0.7f;
            Vector3 position = FlightCenter + new Vector3(offset.x, Random.Range(-0.25f, 0.25f), offset.y);
            float yaw = Random.Range(0f, 360f);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            directions[i] = rotation * Vector3.forward;
            desiredVelocities[i] = directions[i] * Random.Range(Mathf.Min(minSpeed, maxSpeed), maxSpeed);
            nextRuleTimes[i] = Time.time + Random.Range(MinRuleInterval, MaxRuleInterval);
            heightMotion[i] = (Random.Range(0f, 100f), Random.Range(1.9f, 3.2f), Random.Range(0.45f, 0.67f));
            insects[i] = Instantiate(insectPrefab, position, rotation).transform;
        }
    }

    private void OnDisable()
    {
        if (insects == null)
        {
            return;
        }

        foreach (Transform insect in insects)
        {
            if (insect != null)
            {
                insect.gameObject.SetActive(false);
                Destroy(insect.gameObject);
            }
        }

        insects = null;
    }

    private void FixedUpdate()
    {
        if (insects == null)
        {
            return;
        }

        float now = Time.fixedTime;
        float step = Time.fixedDeltaTime;
        Vector3 center = FlightCenter;

        for (int i = 0; i < insects.Length; i++)
        {
            positions[i] = insects[i].position;
        }

        for (int i = 0; i < insects.Length; i++)
        {
            if (now >= nextRuleTimes[i])
            {
                desiredVelocities[i] = ApplyFlockingRules(i);
                nextRuleTimes[i] = now + Random.Range(MinRuleInterval, MaxRuleInterval);
            }
        }

        for (int i = 0; i < insects.Length; i++)
        {
            Vector3 offset = positions[i] - center;
            Vector3 outward = Vector3.ProjectOnPlane(offset, Vector3.up);
            float returnWeight = Mathf.InverseLerp(flightRadius * 0.55f, flightRadius, outward.magnitude);
            Vector3 desiredDirection = desiredVelocities[i].normalized
                - outward.normalized * returnWeight * 2.4f;
            var (phase, frequency, amplitude) = heightMotion[i];
            float targetHeightOffset = Mathf.Sin(now * frequency + phase) * amplitude
                + Mathf.Sin(now * frequency * 1.65f + phase * 1.7f) * 0.16f;
            float heightError = targetHeightOffset - offset.y;
            desiredDirection.y = Mathf.Clamp(desiredDirection.y, -0.25f, 0.25f)
                + Mathf.Clamp(heightError * 3.2f, -1.25f, 1.25f);
            if (desiredDirection.sqrMagnitude > 0.0001f)
            {
                directions[i] = Vector3.RotateTowards(
                    directions[i], desiredDirection.normalized, rotationSpeed * step, 0f);
            }

            Vector3 position = positions[i] + directions[i] * (desiredVelocities[i].magnitude * step);
            position.y = Mathf.Clamp(position.y, center.y - MaxHeightOffset, center.y + MaxHeightOffset);
            Vector3 heading = Vector3.ProjectOnPlane(directions[i], Vector3.up);
            Quaternion rotation = heading.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(heading) : insects[i].rotation;
            insects[i].SetPositionAndRotation(position, rotation);
        }
    }

    // Adapted from gameAIUnity/mv/demos/flocking.unitypackage (Flock.FlockingRules).
    private Vector3 ApplyFlockingRules(int index)
    {
        Vector3 position = positions[index];
        Vector3 cohesion = Vector3.zero;
        Vector3 alignment = Vector3.zero;
        Vector3 separation = Vector3.zero;
        int neighbourCount = 0;

        for (int i = 0; i < positions.Length; i++)
        {
            Vector3 offset = positions[i] - position;
            float squaredDistance = offset.sqrMagnitude;
            if (i == index || squaredDistance > neighbourRadius * neighbourRadius)
            {
                continue;
            }

            cohesion += positions[i];
            alignment += directions[i] * desiredVelocities[i].magnitude;
            // Repel neighbours and keep the inverse-distance force finite at very short distances.
            separation -= offset / Mathf.Max(squaredDistance, 0.04f);
            neighbourCount++;
        }

        if (neighbourCount == 0)
        {
            return desiredVelocities[index];
        }

        alignment /= neighbourCount;
        float speed = Mathf.Clamp(alignment.magnitude, Mathf.Min(minSpeed, maxSpeed), maxSpeed);
        cohesion = (cohesion / neighbourCount - position).normalized * speed;
        Vector3 direction = cohesion * 0.75f + alignment * 0.65f + separation * 0.58f;
        return direction.sqrMagnitude > 0.0001f
            ? direction.normalized * speed : desiredVelocities[index];
    }
}

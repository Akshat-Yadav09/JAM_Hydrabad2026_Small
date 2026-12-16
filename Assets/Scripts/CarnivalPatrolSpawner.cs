using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalPatrolSpawner : MonoBehaviour
{
    [SerializeField] private List<CarnivalPatrolLogic> policePrefabs;

    [SerializeField] private float spawnRadius = 50f;
    [SerializeField] private float repositionDistance = 100f;
    [SerializeField] private int maxPoliceCars = 0;
    [SerializeField] private float heightCheck = 100f;

    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float spawnInterval = 1.5f;
    [SerializeField] private float roadblockCarMass = 4000f;

    [Tooltip("Distance police prefer to appear at, when there is a clear way to the player from there.")]
    [SerializeField] private float approachRadius = 70f;

    // Four directions, four distances, three lanes
    private const int ApproachSpots = 48;

    private float _nextSpawn;

    public IReadOnlyList<CarnivalPatrolLogic> ActiveCars => _activePoliceCars;

    private Transform target;
    RaycastHit hit;

    private List<CarnivalPatrolLogic> _activePoliceCars = new List<CarnivalPatrolLogic>();

    private void Update()
    {
        if (target == null)
            return;

        // Check if a Police Car is Stuck
        for (int i = 0; i < _activePoliceCars.Count; i++)
        {
            CarnivalPatrolLogic car = _activePoliceCars[i];
            float distance = Vector3.Distance(car.transform.position, target.position);

            // A police car held up right beside the player is boxing them in, not lost
            if (car.IsStuck() && distance < 25f)
                car.ResetIsStuck();

            // Is Stuck or too far from target
            if (car.IsStuck() || distance >= repositionDistance)
            {
                RespawnPoliceCar(car);
            }
        }

        if (_activePoliceCars.Count < maxPoliceCars && Time.time >= _nextSpawn)
        {
            _nextSpawn = Time.time + spawnInterval;
            SpawnPolice();
        }
    }

    private void SpawnPolice()
    {
        if (GetValidSpawnPosition(out Vector3 spawn_position))
        {
            // Spawn the police car
            CarnivalPatrolLogic selected_car = policePrefabs[Random.Range(0, policePrefabs.Count)];
            CarnivalPatrolLogic police_car = Instantiate(selected_car, spawn_position, FacingTarget(spawn_position));
            police_car.SetTarget(target);

            _activePoliceCars.Add(police_car);

            CarnivalAudioManager.Instance.TryPoliceSfx();
        }
    }

    // Looks first for somewhere with a clear run at the player, so police arrive instead of driving into
    // the back of a building. Falls back to anywhere on the ground.
    private bool GetValidSpawnPosition(out Vector3 spawn_position)
    {
        Vector3 heading = target.TryGetComponent(out Rigidbody body) ? body.linearVelocity : Vector3.zero;
        heading.y = 0f;

        // Roads run along the world axes, so straight north, south, east or west of the player is the
        // likeliest to be on their road. Start somewhere random so police do not always come the same way.
        int first = Random.Range(0, ApproachSpots);
        for (int i = 0; i < ApproachSpots; i++)
        {
            int index = (first + i * 7) % ApproachSpots;
            Vector3 along = Quaternion.Euler(0f, 90f * (index % 4), 0f) * Vector3.forward;
            float distance = approachRadius * (1f - 0.12f * (index / 4 % 4));
            float sideways = 4f * (index / 16 - 1);
            Vector3 point = target.position + along * distance + Vector3.Cross(Vector3.up, along) * sideways;

            if (!TryGetGroundBelow(point, out spawn_position))
                continue;

            // Not in front of a moving player, where it would appear out of nowhere
            if (heading.magnitude > 5f && Vector3.Angle(heading, spawn_position - target.position) < 50f)
                continue;

            if (HasRoom(spawn_position, FacingTarget(spawn_position)) && HasClearRun(spawn_position, target, groundLayer))
                return true;
        }

        return TryGetRandomSpot(spawnRadius, out spawn_position);
    }

    private bool TryGetRandomSpot(float radius, out Vector3 spot)
    {
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        return TryGetGroundBelow(target.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius), out spot);
    }

    private bool TryGetGroundBelow(Vector3 point, out Vector3 spot)
    {
        Vector3 above = point + Vector3.up * heightCheck;
        spot = above;

        // Raycast to check the first thing below is ground
        if (!Physics.Raycast(above, Vector3.down, out hit, heightCheck + 1f) || (groundLayer.value & (1 << hit.collider.gameObject.layer)) == 0)
            return false;

        spot = hit.point;
        return true;
    }

    private Quaternion FacingTarget(Vector3 from)
    {
        Vector3 direction = target.position - from;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.01f ? Quaternion.LookRotation(direction) : Quaternion.identity;
    }

    // Nothing but ground where the car would stand. Buildings and props are triggers until touched.
    private bool HasRoom(Vector3 spot, Quaternion rotation)
    {
        return !Physics.CheckBox(spot + Vector3.up * 1.4f, new Vector3(1.2f, 0.6f, 3f), rotation, ~groundLayer.value,
            QueryTriggerInteraction.Collide);
    }

    /// <summary>Whether a police car at the spot could drive straight to the target.</summary>
    public static bool HasClearRun(Vector3 spot, Transform target, LayerMask groundLayer)
    {
        Vector3 from = spot + Vector3.up * 1.5f;
        Vector3 to = target.position + Vector3.up * 1.5f - from;

        foreach (RaycastHit blocker in Physics.SphereCastAll(from, 1.3f, to.normalized, to.magnitude, ~groundLayer.value,
                     QueryTriggerInteraction.Collide))
        {
            if (!blocker.collider.transform.IsChildOf(target) && Blocks(blocker.collider))
                return false;
        }

        return true;
    }

    private void RespawnPoliceCar(CarnivalPatrolLogic police_car)
    {
        if (GetValidSpawnPosition(out Vector3 spawn_position))
        {
            Quaternion rotation = FacingTarget(spawn_position);

            // The rigidbody has to move too, or interpolation can put the car straight back
            if (police_car.TryGetComponent(out Rigidbody body))
            {
                body.position = spawn_position;
                body.rotation = rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            police_car.transform.SetPositionAndRotation(spawn_position, rotation);
            police_car.ResetIsStuck();
        }
    }

    public void SetTarget(Transform target)
    {
        this.target = target;

        // Update all active police cars
        for (int i = 0; i < _activePoliceCars.Count; i++)
        {
            _activePoliceCars[i].SetTarget(target);
        }
    }

    public void SetMaxSpawnCount(int maxPoliceCars)
    {
        this.maxPoliceCars = maxPoliceCars;

        // Send home the ones farthest away first
        while (_activePoliceCars.Count > Mathf.Max(0, maxPoliceCars))
        {
            int farthest = 0;
            for (int i = 1; i < _activePoliceCars.Count; i++)
            {
                if ((_activePoliceCars[i].transform.position - target.position).sqrMagnitude >
                    (_activePoliceCars[farthest].transform.position - target.position).sqrMagnitude)
                    farthest = i;
            }

            Destroy(_activePoliceCars[farthest].gameObject);
            _activePoliceCars.RemoveAt(farthest);
        }
    }

    /// <summary>
    /// Finds clear, level ground near the given height where a police car could stand. A smaller half length
    /// checks just a slice of the space, to measure how wide an opening is.
    /// </summary>
    public bool TryFindParkingSpot(Vector3 position, Quaternion rotation, float height, float halfLength, out Vector3 spot)
    {
        spot = default;

        if (!Physics.Raycast(position + Vector3.up * (height - position.y + 20f), Vector3.down, out RaycastHit ground, 40f, groundLayer,
                QueryTriggerInteraction.Ignore))
            return false;

        if (ground.normal.y < 0.9f || Mathf.Abs(ground.point.y - height) > 3f)
            return false;

        spot = ground.point + Vector3.up * 0.8f;

        // Nothing big already standing there
        foreach (Collider other in Physics.OverlapBox(spot + Vector3.up * 0.6f, new Vector3(1.2f, 0.6f, halfLength), rotation,
                     ~groundLayer.value, QueryTriggerInteraction.Collide))
        {
            if (Blocks(other))
                return false;
        }

        return true;
    }

    // Whether a police car cannot go through this. Buildings and props are triggers until touched.
    private static bool Blocks(Collider other)
    {
        // Things that move will have moved by the time it matters
        if (other.GetComponentInParent<Rigidbody>() != null)
            return false;

        // Police drive through small props, but not through anything bigger
        if (other.TryGetComponent(out CarnivalDestroyableSystem destroyable))
            return destroyable.RequiredLevel > 2;

        return !other.isTrigger;
    }

    /// <summary>A parked police car that does not chase. It is heavy, so only a big car shoves it aside.</summary>
    public GameObject CreateRoadblockCar(Vector3 position, Quaternion rotation)
    {
        CarnivalPatrolLogic car = Instantiate(policePrefabs[Random.Range(0, policePrefabs.Count)], position, rotation);
        car.enabled = false;

        if (car.TryGetComponent(out CarnivalVehicleController vehicle))
            vehicle.SetIsBraking(true);
        if (car.TryGetComponent(out Rigidbody body))
            body.mass = roadblockCarMass;

        return car.gameObject;
    }
}

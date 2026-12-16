using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wanted level. Smashing things raises up to five stars; losing the police lowers them again.
/// More stars mean more and faster police, then roadblocks. Getting boxed in while slow is a bust.
/// Added to the player controller at runtime; add the component to the prefab to tune the values.
/// </summary>
public class CarnivalWantedSystem : MonoBehaviour
{
    public static CarnivalWantedSystem Instance { get; private set; }

    private const int MaxStars = 5;

    [Header("Heat")]
    [Tooltip("Heat needed for each of the five stars.")]
    [SerializeField] private float[] _heatForStar = { 5f, 20f, 45f, 80f, 130f };
    [SerializeField] private float _maxHeat = 160f;
    [SerializeField] private float _heatPerProp = 1f;
    [SerializeField] private float _heatPerCar = 6f;
    [SerializeField] private float _heatPerBuilding = 10f;

    [Header("Escaping")]
    [Tooltip("A police car this close can see you.")]
    [SerializeField] private float _sightRadius = 60f;
    [Tooltip("Seconds no police car must have seen you before heat starts to drop.")]
    [SerializeField] private float _loseSightTime = 8f;
    [Tooltip("Longest the police search before heat can drop, if none of them has found you yet.")]
    [SerializeField] private float _searchTime = 25f;
    [Tooltip("Seconds without smashing anything before heat starts to drop.")]
    [SerializeField] private float _quietTimeBeforeCooling = 4f;
    [SerializeField] private float _coolingPerSecond = 8f;

    [Header("Police")]
    [SerializeField] private int[] _copsForStar = { 2, 3, 5, 7, 9 };
    [Tooltip("Police top speed and pull, as a share of the player's car.")]
    [SerializeField] private float[] _copSpeedForStar = { 0.8f, 0.9f, 1f, 1.12f, 1.25f };
    [Tooltip("Shortest time between two police hits that cost fuel.")]
    [SerializeField] private float _hitCooldown = 1.5f;

    [Header("Roadblocks")]
    [SerializeField] private int _roadblockStars = 3;
    [Tooltip("Seconds between roadblocks at three, four and five stars.")]
    [SerializeField] private float[] _roadblockIntervals = { 14f, 10f, 7f };
    [Tooltip("Seconds of driving at current speed between the warning and the roadblock.")]
    [SerializeField] private float _roadblockWarning = 3.5f;

    [Header("Busted")]
    [Tooltip("Seconds of being slow next to a police car before you are busted.")]
    [SerializeField] private float _bustedTime = 3f;
    [Tooltip("Seconds after a bust in which nothing raises the wanted level.")]
    [SerializeField] private float _bustedGrace = 6f;

    private CarnivalPatrolSpawner _spawner;
    private readonly List<GameObject> _roadblock = new List<GameObject>();
    private readonly List<(Vector3 from, Vector3 to)> _roads = new List<(Vector3 from, Vector3 to)>();
    private float _roadblockExpires;
    private float _nextRoadblock;

    private float _heat;
    private float _lastCrimeTime = -100f;
    private float _lastSeenTime = -100f;
    private bool _found;
    private float _wantedSince;
    private float _nextHit;
    private float _graceUntil;
    private float _bustTimer;
    private bool _isCooling;

    private CarnivalVehicleController _measuredVehicle;
    private float _playerRadius;

    private string _message = "";
    private float _messageUntil;
    private Texture2D _star;
    private Texture2D _pixel;
    private GUIStyle _messageStyle;

    public int Stars { get; private set; }

    private void Awake()
    {
        Instance = this;
        _spawner = GetComponent<CarnivalPatrolSpawner>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Called for everything the player damages.</summary>
    public void ReportCrime(CarnivalDestroyableSystem.DestructionType type, bool fullDestruction)
    {
        float heat;
        switch (type)
        {
            case CarnivalDestroyableSystem.DestructionType.Building: heat = _heatPerBuilding; break;
            case CarnivalDestroyableSystem.DestructionType.TrafficCar:
            case CarnivalDestroyableSystem.DestructionType.CopCar: heat = _heatPerCar; break;
            default: heat = _heatPerProp; break;
        }

        AddHeat(fullDestruction ? heat : heat * 0.4f);
    }

    /// <summary>Called when a police car hits the player. False if this hit should cost nothing.</summary>
    public bool TryTakeCopHit()
    {
        if (Time.time < _nextHit || Time.time < _graceUntil)
            return false;

        // Being rammed costs fuel but adds no heat, or one touch would make the police impossible to shake off
        _nextHit = Time.time + _hitCooldown;
        return true;
    }

    private void AddHeat(float amount)
    {
        if (Time.time < _graceUntil)
            return;

        _heat = Mathf.Min(_maxHeat, _heat + amount);
        _lastCrimeTime = Time.time;
    }

    private void Update()
    {
        CarnivalGameManager game = CarnivalGameManager.Instance;
        CarnivalVehicleController player = game != null ? game.GetActiveVehicle() : null;
        if (player == null || _spawner == null || Time.deltaTime <= 0f)
            return;

        UpdateHeat(player);
        UpdatePolice(game, player);
        UpdateRoadblock(player);
        UpdateBusted(game, player);
    }

    private void UpdateHeat(CarnivalVehicleController player)
    {
        if (NearestCopDistance(player.transform.position) < _sightRadius)
        {
            _found = true;
            _lastSeenTime = Time.time;
        }

        bool lost = _found ? Time.time - _lastSeenTime > _loseSightTime : Stars == 0 || Time.time - _wantedSince > _searchTime;
        _isCooling = _heat > 0f && lost && Time.time - _lastCrimeTime > _quietTimeBeforeCooling;
        if (_isCooling)
            _heat = Mathf.Max(0f, _heat - _coolingPerSecond * Time.deltaTime);

        int stars = 0;
        while (stars < MaxStars && stars < _heatForStar.Length && _heat >= _heatForStar[stars])
            stars++;

        if (stars > Stars)
        {
            // Police have to find you before you can shake them off
            if (Stars == 0)
            {
                _found = false;
                _wantedSince = Time.time;
            }

            Show($"WANTED LEVEL {stars}", 1.5f);
            if (stars == _roadblockStars)
                _nextRoadblock = Time.time + 2f;
        }
        else if (stars == 0 && Stars > 0 && Time.time >= _graceUntil)
        {
            Show("YOU LOST THEM", 2f);
        }

        Stars = stars;
    }

    private void UpdatePolice(CarnivalGameManager game, CarnivalVehicleController player)
    {
        if (Stars == 0)
        {
            _spawner.SetMaxSpawnCount(0);
            return;
        }

        // Bigger cars attract a few more
        _spawner.SetMaxSpawnCount(_copsForStar[Stars - 1] + (game.CurrentPlayerLevel - 1) / 2);

        float share = _copSpeedForStar[Stars - 1];
        foreach (CarnivalPatrolLogic cop in _spawner.ActiveCars)
        {
            if (cop.TryGetComponent(out CarnivalVehicleController vehicle))
                vehicle.SetPerformance(player.TopSpeed * share, player.Acceleration * share);
        }
    }

    private float NearestCopDistance(Vector3 from)
    {
        float nearest = float.MaxValue;

        foreach (CarnivalPatrolLogic cop in _spawner.ActiveCars)
            nearest = Mathf.Min(nearest, Vector3.Distance(from, cop.transform.position));

        foreach (GameObject car in _roadblock)
        {
            if (car != null)
                nearest = Mathf.Min(nearest, Vector3.Distance(from, car.transform.position));
        }

        return nearest;
    }

    private void UpdateRoadblock(CarnivalVehicleController player)
    {
        Vector3 position = player.transform.position;

        if (_roadblock.Count > 0)
        {
            bool behind = true;
            foreach (GameObject car in _roadblock)
            {
                if (car == null)
                    continue;

                Vector3 to_car = car.transform.position - position;
                if (to_car.magnitude < 60f || Vector3.Dot(to_car, player.GetRigidBody().linearVelocity) > 0f)
                    behind = false;
            }

            if (behind || Time.time >= _roadblockExpires || Stars < _roadblockStars)
                ClearRoadblock();
            return;
        }

        if (Stars < _roadblockStars || Time.time < _nextRoadblock)
            return;

        // Try again shortly if there is nowhere to put one
        _nextRoadblock = Time.time + 0.5f;
        if (TryPlaceRoadblock(player))
        {
            _nextRoadblock = Time.time + _roadblockIntervals[Mathf.Clamp(Stars - _roadblockStars, 0, _roadblockIntervals.Length - 1)];
            _roadblockExpires = Time.time + 25f;
            Show("ROADBLOCK AHEAD!", 2.5f);
        }
    }

    // Parks police cars across the road
    private bool TryPlaceRoadblock(CarnivalVehicleController player)
    {
        Vector3 velocity = player.GetRigidBody().linearVelocity;
        velocity.y = 0f;
        if (velocity.magnitude < player.TopSpeed * 0.3f)
            return false;

        // Roads run along the world axes, so only block when the player is driving along one
        Vector3 forward = Mathf.Abs(velocity.x) > Mathf.Abs(velocity.z)
            ? new Vector3(Mathf.Sign(velocity.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(velocity.z));
        if (Vector3.Angle(forward, velocity) > 20f)
            return false;

        float distance = Mathf.Max(40f, velocity.magnitude * _roadblockWarning);
        for (int step = 0; step < 3; step++)
        {
            Vector3 wanted = player.transform.position + forward * (distance * (1f + 0.25f * step));
            if (TryFindRoad(wanted, forward, out Vector3 centre) && TryBlockRoad(centre, forward, player.transform.position.y))
                return true;
        }

        return false;
    }

    // Two cars end to end close the whole road. From four stars more are parked outside them, over the pavements
    private bool TryBlockRoad(Vector3 centre, Vector3 forward, float height)
    {
        const float carLength = 6f; // police cars are just under this

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Quaternion across = Quaternion.LookRotation(right);
        bool Clear(float offset, out Vector3 spot) =>
            _spawner.TryFindParkingSpot(centre + right * offset, across, height, carLength * 0.5f - 0.1f, out spot);

        // Never half a roadblock: with no room for both, it is tried further along
        if (!Clear(-carLength * 0.5f, out Vector3 one) || !Clear(carLength * 0.5f, out Vector3 other))
            return false;

        _roadblock.Add(_spawner.CreateRoadblockCar(one, across));
        _roadblock.Add(_spawner.CreateRoadblockCar(other, across));

        if (Stars > _roadblockStars)
        {
            foreach (float offset in new[] { -carLength * 1.5f, carLength * 1.5f })
            {
                if (Clear(offset, out Vector3 outer))
                    _roadblock.Add(_spawner.CreateRoadblockCar(outer, across));
            }
        }

        return true;
    }

    // The middle of a road nearest the wanted spot, using the paths the civilian traffic drives
    private bool TryFindRoad(Vector3 wanted, Vector3 forward, out Vector3 point)
    {
        _roads.Clear();
        foreach (CarnivalCivilianSpawner traffic in CarnivalCivilianSpawner.All)
        {
            if (traffic.isActiveAndEnabled)
                traffic.AddRoadSegments(_roads);
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        point = default;
        float best = float.MaxValue;

        foreach ((Vector3 from, Vector3 to) in _roads)
        {
            Vector3 along = to - from;
            along.y = 0f;
            float length = along.magnitude;
            // Only roads running the way the player is going
            if (length < 1f || Mathf.Abs(Vector3.Dot(along / length, forward)) < 0.95f)
                continue;

            Vector3 nearest = from + along / length * Mathf.Clamp(Vector3.Dot(wanted - from, along / length), 0f, length);
            Vector3 miss = nearest - wanted;
            float sideways = Mathf.Abs(Vector3.Dot(miss, right));
            float short_or_far = Mathf.Abs(Vector3.Dot(miss, forward));
            if (sideways > 10f || short_or_far > 15f || sideways + short_or_far >= best)
                continue;

            best = sideways + short_or_far;
            // The path is the traffic's lane, to the right of the middle of the road
            point = nearest - Vector3.Cross(Vector3.up, along / length) * _laneFromMiddle;
        }

        return best < float.MaxValue;
    }

    // How far the traffic's lanes are from the middle of the road
    private const float _laneFromMiddle = 2.25f;

    private void ClearRoadblock()
    {
        foreach (GameObject car in _roadblock)
        {
            if (car != null)
                Destroy(car);
        }

        _roadblock.Clear();
    }

    public bool Busted { get; private set; }

    private void UpdateBusted(CarnivalGameManager game, CarnivalVehicleController player)
    {
        if (player != _measuredVehicle)
            Measure(player);

        bool slow = player.GetRigidBody().linearVelocity.magnitude < player.TopSpeed * 0.2f;
        // Reaches past CarnivalPatrolLogic's hold distance, where a police car stops to make the arrest
        bool cornered = Stars > 0 && slow && NearestCopDistance(player.transform.position) < _playerRadius + 6f;

        _bustTimer = cornered ? _bustTimer + Time.deltaTime : Mathf.Max(0f, _bustTimer - 2f * Time.deltaTime);
        if (cornered) Show("POLICE HAVE GOT YOU! DRIVE AWAY!", 0.2f);
        if (_bustTimer < _bustedTime)
            return;

        // Caught: the run is over. The game over screen opens on an empty tank, and Busted picks its message
        Busted = true;
        game.CurrentFuelAmount = 0f;
        _bustTimer = 0f;
        _heat = 0f;
        Stars = 0;
        _graceUntil = Time.time + _bustedGrace;
        _spawner.SetMaxSpawnCount(0);
        ClearRoadblock();
    }

    // How far the player's car reaches from its middle, which grows with each level
    private void Measure(CarnivalVehicleController player)
    {
        _measuredVehicle = player;
        _playerRadius = 2f;

        foreach (Collider part in player.GetComponentsInChildren<Collider>())
        {
            // The debris magnet is a large trigger, not part of the car
            if (part.isTrigger)
                continue;

            Vector3 extents = part.bounds.extents;
            float reach = Vector3.Distance(part.bounds.center, player.transform.position) + Mathf.Max(extents.x, extents.z);
            _playerRadius = Mathf.Clamp(reach, _playerRadius, 12f);
        }
    }

    private void Show(string message, float seconds)
    {
        _message = message;
        _messageUntil = Time.time + seconds;
    }

    // Optional art behind the police messages: a UI Image with this name, placed directly under UI.
    // It is shown only while a message is up, and the text is fitted inside it.
    private const string MessageBarName = "notification bar";
    private RectTransform _messageBar;
    private bool _messageBarSearched;
    private readonly Vector3[] _barCorners = new Vector3[4];

    private void LateUpdate()
    {
        if (!_messageBarSearched)
        {
            _messageBarSearched = true;
            GameObject ui = GameObject.Find("UI");
            Transform bar = null;
            if (ui != null)
            {
                // Transform.Find also finds it when it is switched off; the second name allows a trailing space
                bar = ui.transform.Find(MessageBarName);
                if (bar == null) bar = ui.transform.Find(MessageBarName + " ");
            }
            _messageBar = bar as RectTransform;
        }

        // How far the messages below the police message must move down to clear its bar
        TopMessageShift = _messageBar != null ? Mathf.Max(0f, ScreenRect(_messageBar).yMax + 6f - 100f) : 0f;

        // Done here, not in OnGUI, so that the bar also goes away while paused
        if (_messageBar != null)
        {
            bool show = Time.timeScale > 0f && Time.time < _messageUntil;
            if (_messageBar.gameObject.activeSelf != show)
                _messageBar.gameObject.SetActive(show);
        }
    }

    public static float TopMessageShift { get; private set; }

    private Rect ScreenRect(RectTransform area)
    {
        area.GetWorldCorners(_barCorners); // screen pixels for an overlay canvas, y upwards
        Vector3 bottomLeft = _barCorners[0], topRight = _barCorners[2];
        return new Rect(bottomLeft.x, Screen.height - topRight.y, topRight.x - bottomLeft.x, topRight.y - bottomLeft.y);
    }

    // Sizes the text by the bar's height, then shrinks it if a long message would spill over the sides
    private void FitMessage(Rect bar)
    {
        _messageStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(bar.height * 0.35f));
        float width = _messageStyle.CalcSize(new GUIContent(_message)).x;
        if (width > bar.width * 0.85f)
            _messageStyle.fontSize = Mathf.Max(1, Mathf.FloorToInt(_messageStyle.fontSize * bar.width * 0.85f / width));
    }

    private void OnGUI()
    {
        // Hidden while paused, loading or on the game over screen
        if (Time.timeScale <= 0f)
            return;

        EnsureUI();

        const float size = 34f;
        float left = (Screen.width - MaxStars * size) * 0.5f;

        if (_heat > 0f)
        {
            bool blink = _isCooling && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            for (int i = 0; i < MaxStars; i++)
            {
                GUI.color = i < Stars && !blink ? new Color(1f, 0.82f, 0.18f) : new Color(0.1f, 0.05f, 0.15f, 0.55f);
                GUI.DrawTexture(new Rect(left + i * size, 16f, size, size), _star);
            }
        }

        if (Time.time < _messageUntil)
        {
            var rect = new Rect(0f, 56f, Screen.width, 40f);
            _messageStyle.fontSize = 26;
            if (_messageBar != null)
            {
                rect = ScreenRect(_messageBar);
                FitMessage(rect);
            }

            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), _message, _messageStyle);
            GUI.color = Color.white;
            GUI.Label(rect, _message, _messageStyle);
        }

        if (_bustTimer > 0f)
        {
            var bar = new Rect(Screen.width * 0.5f - 110f, 100f + TopMessageShift, 220f, 14f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(bar, _pixel);
            GUI.color = new Color(0.9f, 0.15f, 0.2f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(_bustTimer / _bustedTime), bar.height), _pixel);
        }

        GUI.color = Color.white;
    }

    private void EnsureUI()
    {
        if (_star != null)
            return;

        _pixel = Texture2D.whiteTexture;
        _star = MakeStar(64);
        _messageStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            font = CarnivalFont.ZeroCool,
            wordWrap = false,
            clipping = TextClipping.Overflow,
            alignment = TextAnchor.MiddleCenter
        };
        _messageStyle.normal.textColor = Color.white;
    }

    // A white five-pointed star, tinted when drawn
    private static Texture2D MakeStar(int size)
    {
        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = (90f + i * 36f) * Mathf.Deg2Rad;
            float radius = (i % 2 == 0 ? 0.48f : 0.21f) * size;
            points[i] = new Vector2(size * 0.5f + Mathf.Cos(angle) * radius, size * 0.5f + Mathf.Sin(angle) * radius);
        }

        var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var pixel = new Vector2(x + 0.5f, y + 0.5f);
                bool inside = false;
                for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                {
                    Vector2 a = points[i], b = points[j];
                    if ((a.y > pixel.y) != (b.y > pixel.y) && pixel.x < (b.x - a.x) * (pixel.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;
                }

                texture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        }

        texture.Apply();
        return texture;
    }
}

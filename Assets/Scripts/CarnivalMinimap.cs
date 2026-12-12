using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Round minimap in the top-right corner of the gameplay HUD. The map turns with the car, so up is always
/// ahead. Shows the city from above, the player, police, fuel and Wi-Fi rivals, the distance to the nearest
/// fuel, and a warning when the tank is low.
/// </summary>
public class CarnivalMinimap : MonoBehaviour
{
    // Sizes are in pixels on a 1080p screen
    private const float Diameter = 260f;
    private const float Padding = 26f;

    private const float QuadMargin = 1.14f;     // room for the shadow; matches the shader
    private const float RimAt = 0.82f;          // where markers that are off the map sit, as a fraction of the radius
    private const float LookAhead = 0.22f;      // how far below the middle the player sits
    private const float LowFuel = 0.25f;
    private const float PoliceHintRange = 260f; // police further than this are not pointed at

    private static readonly Color Gold = new Color(1f, 0.80f, 0.22f);
    private static readonly Color Alarm = new Color(1f, 0.24f, 0.30f);
    private static readonly Color PoliceBlue = new Color(0.25f, 0.55f, 1f);
    private static readonly Color FuelGreen = new Color(0.16f, 0.82f, 0.36f);
    private static readonly Color RivalCyan = new Color(0f, 0.92f, 0.88f);

    private static CarnivalMinimap _instance;

    private Camera _minimapCam;
    private RenderTexture _minimapRT;
    private Material _discMaterial;
    private float _heading;
    private float _headingVelocity;

    private Texture2D _playerIcon;
    private Texture2D _policeRedIcon;
    private Texture2D _policeBlueIcon;
    private Texture2D _rivalIcon;
    private Texture2D _fuelIcon;
    private Texture2D _fuelPointer;
    private Texture2D _policePointer;
    private Texture2D _northBadge;
    private GUIStyle _northStyle;
    private GUIStyle _readoutStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("CarnivalMinimap");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CarnivalMinimap>();
        SceneManager.sceneLoaded += _instance.OnSceneLoaded;
        _instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _instance = null;
        }
        CleanupCamera();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex == 1)
        {
            EnsureMinimapCamera();
        }
        else
        {
            CleanupCamera();
        }
    }

    private void EnsureMinimapCamera()
    {
        if (_minimapCam != null) return;

        _minimapRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
        {
            name = "CarnivalMinimapRT",
            filterMode = FilterMode.Bilinear
        };
        _minimapRT.Create();

        GameObject camObj = new GameObject("CarnivalMinimapCamera");
        camObj.transform.SetParent(transform, false);
        _minimapCam = camObj.AddComponent<Camera>();
        _minimapCam.orthographic = true;
        _minimapCam.orthographicSize = 70f;
        _minimapCam.nearClipPlane = 5f;
        _minimapCam.farClipPlane = 260f;
        _minimapCam.clearFlags = CameraClearFlags.SolidColor;
        _minimapCam.backgroundColor = new Color(0.14f, 0.08f, 0.22f, 1f);
        _minimapCam.targetTexture = _minimapRT;
        _minimapCam.depth = -10;
        _minimapCam.allowHDR = false;
        _minimapCam.allowMSAA = false;
        _minimapCam.useOcclusionCulling = false;
        // Hide UI layer (layer 5) from top-down camera
        _minimapCam.cullingMask = ~(1 << 5);

        UniversalAdditionalCameraData data = _minimapCam.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
    }

    private void CleanupCamera()
    {
        if (_minimapCam != null)
        {
            _minimapCam.targetTexture = null;
            Destroy(_minimapCam.gameObject);
            _minimapCam = null;
        }
        if (_minimapRT != null)
        {
            _minimapRT.Release();
            Destroy(_minimapRT);
            _minimapRT = null;
        }
    }

    private void LateUpdate()
    {
        CarnivalGameManager game = CarnivalGameManager.Instance;
        if (_minimapCam == null || game == null) return;

        var vehicle = game.GetActiveVehicle();
        if (vehicle == null) return;

        // Turn with the car, a little behind it so that spins and bumps do not shake the map
        Vector3 forward = vehicle.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.1f)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            _heading = Mathf.SmoothDampAngle(_heading, yaw, ref _headingVelocity, 0.2f);
        }

        // Zoom out as the car grows, and a little more at speed
        float level_size = 62f + (game.CurrentPlayerLevel - 1) * 18f;
        float target_size = level_size * (1f + 0.25f * Mathf.Clamp01(game.SpeedometerPercentGUI));
        _minimapCam.orthographicSize = Mathf.Lerp(_minimapCam.orthographicSize, target_size, 1f - Mathf.Exp(-2f * Time.deltaTime));

        // Aim ahead of the car, to show more of where it is going
        Vector3 ahead = Quaternion.Euler(0f, _heading, 0f) * Vector3.forward;
        Vector3 centre = vehicle.transform.position + ahead * (_minimapCam.orthographicSize * LookAhead);
        _minimapCam.transform.SetPositionAndRotation(
            new Vector3(centre.x, vehicle.transform.position.y + 135f, centre.z),
            Quaternion.Euler(90f, _heading, 0f));
    }

    private void EnsureUI()
    {
        if (_discMaterial != null) return;

        Shader shader = Resources.Load<Shader>("CarnivalAssets/CarnivalMinimap");
        _discMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        _playerIcon = CarnivalMinimapIcons.Arrow(Gold, CarnivalMinimapIcons.Ink);
        _policeRedIcon = CarnivalMinimapIcons.Arrow(Alarm, Color.white);
        _policeBlueIcon = CarnivalMinimapIcons.Arrow(PoliceBlue, Color.white);
        _rivalIcon = CarnivalMinimapIcons.Arrow(RivalCyan, CarnivalMinimapIcons.Ink);
        _fuelIcon = CarnivalMinimapIcons.FuelCan(FuelGreen);
        _fuelPointer = CarnivalMinimapIcons.Pointer(FuelGreen);
        _policePointer = CarnivalMinimapIcons.Pointer(Alarm);
        _northBadge = CarnivalMinimapIcons.Disc(CarnivalMinimapIcons.Ink, Gold);

        _northStyle = new GUIStyle(GUI.skin.label)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset()
        };
        _northStyle.normal.textColor = Color.white;
        _readoutStyle = new GUIStyle(_northStyle);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (SceneManager.GetActiveScene().buildIndex != 1) return;
        if (_minimapCam == null || _minimapRT == null || CarnivalGameManager.Instance == null) return;
        if (Time.timeScale <= 0f) return; // Hidden while paused, loading or on the game over screen

        EnsureUI();

        float scale = Mathf.Max(0.6f, Screen.height / 1080f);
        float radius = Diameter * 0.5f * scale;
        var centre = new Vector2(Screen.width - Padding * scale - radius, Padding * scale + radius);

        CarnivalGameManager game = CarnivalGameManager.Instance;
        bool low = game.CurrentFuelAmount / game.MaxFuelAmount < LowFuel;
        float blink = low ? 0.5f + 0.5f * Mathf.Sin(Time.time * 7f) : 0f;

        float quad = radius * QuadMargin;
        _discMaterial.SetColor("_RimColor", Color.Lerp(Gold, Alarm, blink));
        Graphics.DrawTexture(new Rect(centre.x - quad, centre.y - quad, quad * 2f, quad * 2f), _minimapRT, _discMaterial);

        float nearest_fuel = DrawFuel(centre, radius, scale);
        DrawPolice(centre, radius, scale);
        DrawRivals(centre, radius, scale);
        DrawPlayer(centre, radius, scale);
        DrawNorth(centre, radius, scale);
        DrawFuelReadout(centre, radius, scale, nearest_fuel, low, blink);
    }

    private void DrawPlayer(Vector2 centre, float radius, float scale)
    {
        var vehicle = CarnivalGameManager.Instance.GetActiveVehicle();
        if (vehicle == null) return;

        Vector2 spot = ToMap(vehicle.transform.position);
        DrawIcon(_playerIcon, centre + new Vector2(spot.x, -spot.y) * radius, 40f * scale,
            vehicle.transform.eulerAngles.y - _heading);
    }

    // Drops the cans on the map. The nearest one stays on the rim when off it, so there is always somewhere to head.
    // Returns the distance to it, or a negative number when there is none.
    private float DrawFuel(Vector2 centre, float radius, float scale)
    {
        var vehicle = CarnivalGameManager.Instance.GetActiveVehicle();
        if (vehicle == null) return -1f;

        Vector3 player = vehicle.transform.position;
        CarnivalFuelPickup nearest = null;
        float nearest_distance = float.MaxValue;

        foreach (CarnivalFuelPickup fuel in CarnivalFuelPickup.Available)
        {
            Vector3 offset = fuel.transform.position - player;
            offset.y = 0f;
            if (offset.sqrMagnitude < nearest_distance)
            {
                nearest = fuel;
                nearest_distance = offset.sqrMagnitude;
            }
        }

        foreach (CarnivalFuelPickup fuel in CarnivalFuelPickup.Available)
        {
            if (fuel == nearest) continue;

            Vector2 spot = ToMap(fuel.transform.position);
            if (spot.magnitude <= RimAt)
                DrawIcon(_fuelIcon, centre + new Vector2(spot.x, -spot.y) * radius, 22f * scale, 0f);
        }

        if (nearest == null) return -1f;

        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 6f);
        DrawHeld(nearest.transform.position, centre, radius, _fuelIcon, _fuelPointer, 32f * scale * pulse, 18f * scale);
        return Mathf.Sqrt(nearest_distance);
    }

    private void DrawPolice(Vector2 centre, float radius, float scale)
    {
        CarnivalWantedSystem wanted = CarnivalWantedSystem.Instance;
        bool chasing = wanted != null && wanted.Stars > 0;
        Texture2D icon = chasing && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? _policeBlueIcon : _policeRedIcon;

        foreach (CarnivalPatrolLogic patrol in CarnivalPatrolLogic.All)
        {
            if (!patrol.gameObject.activeInHierarchy) continue;

            Vector2 spot = ToMap(patrol.transform.position);
            if (spot.magnitude <= RimAt)
            {
                DrawIcon(icon, centre + new Vector2(spot.x, -spot.y) * radius, 30f * scale,
                    patrol.transform.eulerAngles.y - _heading);
            }
            else if (chasing && spot.magnitude * _minimapCam.orthographicSize < PoliceHintRange)
            {
                // A small warning on the rim, on the side they are coming from
                Vector2 direction = new Vector2(spot.x, -spot.y).normalized;
                DrawIcon(_policePointer, centre + direction * (radius * 0.9f), 21f * scale, Bearing(spot));
            }
        }
    }

    // Wi-Fi rivals are held on the rim, so their direction is always known
    private void DrawRivals(Vector2 centre, float radius, float scale)
    {
        var net = CarnivalWifiMultiplayer.Instance;
        if (net == null || !net.IsConnected) return;

        foreach (var rival in net.RemotePlayers.Values)
        {
            if (!rival.HasPosition) continue;

            Vector2 spot = Vector2.ClampMagnitude(ToMap(rival.Position), RimAt);
            DrawIcon(_rivalIcon, centre + new Vector2(spot.x, -spot.y) * radius, 28f * scale, 0f);
        }
    }

    private void DrawNorth(Vector2 centre, float radius, float scale)
    {
        float angle = -_heading * Mathf.Deg2Rad;
        Vector2 spot = centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * (radius * 0.965f);

        DrawIcon(_northBadge, spot, 30f * scale, 0f);
        _northStyle.fontSize = Mathf.RoundToInt(14f * scale);
        GUI.Label(new Rect(spot.x - 15f * scale, spot.y - 15f * scale, 30f * scale, 30f * scale), "N", _northStyle);
    }

    private void DrawFuelReadout(Vector2 centre, float radius, float scale, float distance, bool low, float blink)
    {
        if (distance < 0f && !low) return;

        string text = distance < 0f ? "LOW FUEL" : $"{Mathf.RoundToInt(distance)} m";
        if (low && distance >= 0f) text = "LOW FUEL  " + text;

        float width = (low ? 176f : 108f) * scale;
        float height = 32f * scale;
        var pill = new Rect(centre.x - width * 0.5f, centre.y + radius + 17f * scale, width, height);

        Color fill = low ? Color.Lerp(CarnivalMinimapIcons.Ink, Alarm, 0.35f + 0.65f * blink) : CarnivalMinimapIcons.Ink;
        GUI.DrawTexture(pill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, height * 0.5f);
        GUI.DrawTexture(pill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, low ? Color.white : Gold,
            2f * scale, height * 0.5f);

        GUI.DrawTexture(new Rect(pill.x + 8f * scale, pill.y + 4f * scale, 24f * scale, 24f * scale), _fuelIcon);
        _readoutStyle.fontSize = Mathf.RoundToInt(15f * scale);
        GUI.Label(new Rect(pill.x + 24f * scale, pill.y, pill.width - 24f * scale, pill.height), text, _readoutStyle);
    }

    // An icon at its place on the map, or on the rim with a pointer beyond it when it is further off
    private void DrawHeld(Vector3 world, Vector2 centre, float radius, Texture2D icon, Texture2D pointer,
        float size, float pointerSize)
    {
        Vector2 spot = ToMap(world);
        bool off = spot.magnitude > RimAt;
        Vector2 held = Vector2.ClampMagnitude(spot, off ? RimAt - 0.08f : RimAt);
        Vector2 at = centre + new Vector2(held.x, -held.y) * radius;

        DrawIcon(icon, at, size, 0f);
        if (off)
        {
            Vector2 direction = new Vector2(spot.x, -spot.y).normalized;
            DrawIcon(pointer, at + direction * (size * 0.5f + pointerSize * 0.25f), pointerSize, Bearing(spot));
        }
    }

    // Where a world position is on the map: x to the right and y up, with 1 at the edge of the disc
    private Vector2 ToMap(Vector3 world)
    {
        Vector3 offset = world - _minimapCam.transform.position;
        offset.y = 0f;
        Vector3 turned = Quaternion.Euler(0f, -_heading, 0f) * offset;
        return new Vector2(turned.x, turned.z) / _minimapCam.orthographicSize;
    }

    // Clockwise angle from straight up to a map position, in degrees
    private static float Bearing(Vector2 spot) => Mathf.Atan2(spot.x, spot.y) * Mathf.Rad2Deg;

    private static void DrawIcon(Texture2D icon, Vector2 at, float size, float degrees)
    {
        Matrix4x4 before = GUI.matrix;
        if (degrees != 0f)
            GUIUtility.RotateAroundPivot(degrees, at);
        GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), icon);
        GUI.matrix = before;
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Top-down orthographic camera Minimap in the Top-Right corner of the Gameplay HUD.
/// Shows the live city streets from above plus Local Player marker, Remote Wi-Fi Rival dots
/// (clamped to border when off-map), nearby Patrol Car blips and fuel pickups.
/// </summary>
public class CarnivalMinimap : MonoBehaviour
{
    private static CarnivalMinimap _instance;

    private Camera _minimapCam;
    private RenderTexture _minimapRT;

    private Texture2D _frameGoldTex;
    private Texture2D _frameCrimsonTex;
    private Texture2D _playerDotTex;
    private Texture2D _rivalDotTex;
    private Texture2D _patrolDotTex;
    private Texture2D _fuelTex;
    private GUIStyle _headerStyle;
    private GUIStyle _compassStyle;
    private bool _uiReady;

    private readonly List<Transform> _cachedPatrols = new List<Transform>();
    private float _nextPatrolRefresh;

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
        _cachedPatrols.Clear();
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

        _minimapRT = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
        {
            name = "CarnivalMinimapRT",
            filterMode = FilterMode.Bilinear,
            antiAliasing = 1
        };
        _minimapRT.Create();

        GameObject camObj = new GameObject("CarnivalMinimapCamera");
        camObj.transform.SetParent(transform, false);
        _minimapCam = camObj.AddComponent<Camera>();
        _minimapCam.orthographic = true;
        _minimapCam.orthographicSize = 75f;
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
        if (_minimapCam == null || CarnivalGameManager.Instance == null) return;

        var vehicle = CarnivalGameManager.Instance.GetActiveVehicle();
        if (vehicle == null) return;

        // Follow player cleanly from straight above (North-up for crisp navigation)
        Vector3 p = vehicle.transform.position;
        _minimapCam.transform.position = new Vector3(p.x, p.y + 135f, p.z);
        _minimapCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        // Smoothly zoom out as player grows larger
        float targetSize = 68f + (CarnivalGameManager.Instance.CurrentPlayerLevel - 1) * 18f;
        _minimapCam.orthographicSize = Mathf.Lerp(_minimapCam.orthographicSize, targetSize, Time.deltaTime * 3f);

        // Refresh patrol car list only every 2 seconds (zero lag)
        if (Time.unscaledTime >= _nextPatrolRefresh)
        {
            _nextPatrolRefresh = Time.unscaledTime + 2.0f;
            _cachedPatrols.Clear();
            foreach (var patrol in FindObjectsOfType<CarnivalPatrolLogic>())
            {
                if (patrol != null) _cachedPatrols.Add(patrol.transform);
            }
        }
    }

    private void EnsureUI()
    {
        if (_uiReady) return;
        _uiReady = true;

        _frameGoldTex = MakeSolid(new Color(1f, 0.80f, 0.20f, 0.96f));
        _frameCrimsonTex = MakeSolid(new Color(0.55f, 0.08f, 0.24f, 0.95f));
        _playerDotTex = MakeCircle(16, new Color(1f, 0.88f, 0.16f, 1f), new Color(0.2f, 0.05f, 0.25f, 1f));
        _rivalDotTex = MakeCircle(16, new Color(0.0f, 0.96f, 0.88f, 1f), Color.white);
        _patrolDotTex = MakeCircle(12, new Color(1f, 0.20f, 0.28f, 1f), Color.white);
        _fuelTex = MakeDrop(32, new Color(0.15f, 1f, 0.30f, 1f), Color.white);

        _headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, 0.88f, 0.30f) }
        };

        _compassStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
    }

    private void OnGUI()
    {
        if (SceneManager.GetActiveScene().buildIndex != 1) return;
        if (_minimapCam == null || _minimapRT == null) return;
        if (Time.timeScale == 0f) return; // Hide during loading/pause

        EnsureUI();

        float mapSize = 186f;
        float pad = 18f;
        float mapX = Screen.width - mapSize - pad;
        float mapY = pad + 22f;

        // Carnival Gold + Crimson outer frame
        GUI.DrawTexture(new Rect(mapX - 5f, mapY - 24f, mapSize + 10f, mapSize + 29f), _frameGoldTex);
        GUI.DrawTexture(new Rect(mapX - 2f, mapY - 21f, mapSize + 4f, mapSize + 23f), _frameCrimsonTex);

        GUI.Label(new Rect(mapX, mapY - 22f, mapSize, 20f), "CARNIVAL MAP", _headerStyle);

        // Live top-down camera RenderTexture
        Rect mapRect = new Rect(mapX, mapY, mapSize, mapSize);
        GUI.DrawTexture(mapRect, _minimapRT, ScaleMode.StretchToFill, false);

        // North compass marker
        GUI.Label(new Rect(mapX + mapSize * 0.5f - 10f, mapY + 2f, 20f, 16f), "N", _compassStyle);

        // Fuel goes underneath the car markers
        DrawFuel(mapRect);

        // 1. Patrol Car dots
        for (int i = 0; i < _cachedPatrols.Count; i++)
        {
            Transform pt = _cachedPatrols[i];
            if (pt == null) continue;
            DrawWorldMarker(pt.position, mapRect, _patrolDotTex, 9f, clampToEdge: false);
        }

        // 2. Remote Wi-Fi Rival Players (clamped to map border so you always see their direction!)
        var net = CarnivalWifiMultiplayer.Instance;
        if (net != null && net.IsConnected)
        {
            foreach (var rp in net.RemotePlayers.Values)
            {
                if (!rp.HasPosition) continue;
                DrawWorldMarker(rp.Position, mapRect, _rivalDotTex, 13f, clampToEdge: true);
            }
        }

        // 3. Local Player dot (center)
        GUI.DrawTexture(new Rect(mapRect.x + mapSize * 0.5f - 7f, mapRect.y + mapSize * 0.5f - 7f, 14f, 14f), _playerDotTex);
    }

    // Pulsing drops. The nearest one stays on the border when off the map, so there is always somewhere to head.
    private void DrawFuel(Rect mapRect)
    {
        Vector3 player = _minimapCam.transform.position;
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

        float pulse = 1f + 0.18f * Mathf.Sin(Time.time * 6f);
        foreach (CarnivalFuelPickup fuel in CarnivalFuelPickup.Available)
        {
            bool is_nearest = fuel == nearest;
            DrawWorldMarker(fuel.transform.position, mapRect, _fuelTex, (is_nearest ? 20f : 15f) * pulse, clampToEdge: is_nearest);
        }
    }

    private void DrawWorldMarker(Vector3 worldPos, Rect mapRect, Texture2D tex, float size, bool clampToEdge)
    {
        Vector3 vp = _minimapCam.WorldToViewportPoint(worldPos);
        if (!clampToEdge && (vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f))
            return;

        float vx = Mathf.Clamp(vp.x, 0.04f, 0.96f);
        float vy = Mathf.Clamp(vp.y, 0.04f, 0.96f);

        float sx = mapRect.x + vx * mapRect.width;
        float sy = mapRect.y + (1f - vy) * mapRect.height;
        GUI.DrawTexture(new Rect(sx - size * 0.5f, sy - size * 0.5f, size, size), tex);
    }

    private static Texture2D MakeSolid(Color col)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, col);
        t.Apply();
        return t;
    }

    // A fuel drop: round at the bottom, pointed at the top
    private static Texture2D MakeDrop(int size, Color fill, Color border)
    {
        var centre = new Vector2(size * 0.5f, size * 0.37f);
        float radius = size * 0.32f;

        bool Inside(float x, float y)
        {
            if (Vector2.Distance(new Vector2(x, y), centre) <= radius)
                return true;

            // Sides run from the circle up to the tip
            float height = (y - centre.y) / (size - 1f - centre.y);
            return height >= 0f && height <= 1f && Mathf.Abs(x - centre.x) <= radius * (1f - height);
        }

        Texture2D t = new Texture2D(size, size, TextureFormat.ARGB32, false);
        float edge = size * 0.08f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                if (!Inside(px, py)) t.SetPixel(x, y, Color.clear);
                else if (Inside(px - edge, py) && Inside(px + edge, py) && Inside(px, py - edge) && Inside(px, py + edge)) t.SetPixel(x, y, fill);
                else t.SetPixel(x, y, border);
            }
        }
        t.Apply();
        return t;
    }

    private static Texture2D MakeCircle(int size, Color fill, Color border)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.ARGB32, false);
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                if (d <= r - 2f) t.SetPixel(x, y, fill);
                else if (d <= r) t.SetPixel(x, y, border);
                else t.SetPixel(x, y, Color.clear);
            }
        }
        t.Apply();
        return t;
    }
}

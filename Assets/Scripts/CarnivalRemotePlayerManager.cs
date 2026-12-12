using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawns and smoothly interpolates visible 3D rival cars for all connected Local Wi-Fi players
/// in the shared Gameplay map, complete with distinct Carnival colors and floating name/score tags.
/// </summary>
public class CarnivalRemotePlayerManager : MonoBehaviour
{
    private static CarnivalRemotePlayerManager _instance;

    private class RemoteAvatar
    {
        public GameObject Root;
        public int CurrentLevel;
        public string PlayerName;
        public int Score;
        public Color Tint;
        public Vector3 TargetPos;
        public float TargetRotY;
    }

    private readonly Dictionary<string, RemoteAvatar> _avatars = new Dictionary<string, RemoteAvatar>();
    private readonly List<string> _toRemove = new List<string>();
    private readonly Color[] _rivalColors =
    {
        new Color(0.00f, 0.92f, 0.84f), // Electric Cyan
        new Color(1.00f, 0.24f, 0.64f), // Hot Carnival Magenta
        new Color(1.00f, 0.80f, 0.14f), // Bright Gold
        new Color(1.00f, 0.45f, 0.12f)  // Sunset Orange
    };

    private GUIStyle _tagStyle;
    private Texture2D _tagBg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("CarnivalRemotePlayerManager");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CarnivalRemotePlayerManager>();
        SceneManager.sceneLoaded += _instance.OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ClearAllAvatars();
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().buildIndex != 1)
        {
            if (_avatars.Count > 0) ClearAllAvatars();
            return;
        }

        var net = CarnivalWifiMultiplayer.Instance;
        if (net == null || !net.IsConnected)
        {
            if (_avatars.Count > 0) ClearAllAvatars();
            return;
        }

        // Remove disconnected players
        _toRemove.Clear();
        foreach (var kv in _avatars)
        {
            if (!net.RemotePlayers.ContainsKey(kv.Key))
                _toRemove.Add(kv.Key);
        }
        foreach (string id in _toRemove)
        {
            if (_avatars[id].Root != null) Destroy(_avatars[id].Root);
            _avatars.Remove(id);
        }

        // Spawn or update active remote players
        int idx = 0;
        foreach (var kv in net.RemotePlayers)
        {
            var entry = kv.Value;
            if (!entry.HasPosition) continue;

            if (!_avatars.TryGetValue(kv.Key, out var av))
            {
                Color tint = _rivalColors[idx % _rivalColors.Length];
                av = CreateRivalAvatar(kv.Key, entry, tint);
                _avatars[kv.Key] = av;
            }
            idx++;

            av.PlayerName = entry.Name;
            av.Score = entry.Score;
            av.TargetPos = entry.Position;
            av.TargetRotY = entry.RotationY;

            if (av.Root != null)
            {
                float dist = Vector3.Distance(av.Root.transform.position, av.TargetPos);
                if (dist > 40f)
                {
                    av.Root.transform.position = av.TargetPos;
                }
                else
                {
                    av.Root.transform.position = Vector3.Lerp(av.Root.transform.position, av.TargetPos, Time.deltaTime * 14f);
                }

                Quaternion targetRot = Quaternion.Euler(0f, av.TargetRotY, 0f);
                av.Root.transform.rotation = Quaternion.Slerp(av.Root.transform.rotation, targetRot, Time.deltaTime * 14f);

                // Smoothly scale rival car to reflect their current Carnival growth level (1..5)
                float targetScale = 1.0f + (entry.CarLevel - 1) * 0.45f;
                av.Root.transform.localScale = Vector3.Lerp(av.Root.transform.localScale, Vector3.one * targetScale, Time.deltaTime * 4f);
            }
        }
    }

    private RemoteAvatar CreateRivalAvatar(string id, CarnivalWifiMultiplayer.PlayerEntry entry, Color tint)
    {
        GameObject root = new GameObject($"RivalCar_{entry.Name}");
        root.transform.position = entry.Position;
        root.transform.rotation = Quaternion.Euler(0f, entry.RotationY, 0f);

        // Build clean visual car body cloned from player's first stage mesh (or stylized fallback box car)
        GameObject visual = TryClonePlayerVisual(root.transform, tint);
        if (visual == null)
        {
            BuildFallbackCar(root.transform, tint);
        }

        return new RemoteAvatar
        {
            Root = root,
            CurrentLevel = entry.CarLevel,
            PlayerName = entry.Name,
            Score = entry.Score,
            Tint = tint,
            TargetPos = entry.Position,
            TargetRotY = entry.RotationY
        };
    }

    private GameObject TryClonePlayerVisual(Transform parent, Color tint)
    {
        CarnivalVehicleSelector selector = FindObjectOfType<CarnivalVehicleSelector>();
        if (selector == null || selector.transform.childCount == 0) return null;

        GameObject template = selector.transform.GetChild(0).gameObject;
        GameObject clone = Instantiate(template, parent);
        clone.name = "RivalMesh";
        clone.transform.localPosition = Vector3.zero;
        clone.transform.localRotation = Quaternion.identity;
        clone.SetActive(true);

        // Strip all physics, audio, and gameplay scripts so rival is pure visual
        foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        foreach (Collider col in clone.GetComponentsInChildren<Collider>(true)) Destroy(col);
        foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
        foreach (AudioSource audio in clone.GetComponentsInChildren<AudioSource>(true)) Destroy(audio);
        foreach (Camera cam in clone.GetComponentsInChildren<Camera>(true)) Destroy(cam);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material rivalMat = new Material(lit);
        rivalMat.enableInstancing = true;
        if (rivalMat.HasProperty("_BaseColor")) rivalMat.SetColor("_BaseColor", tint);
        if (rivalMat.HasProperty("_Color")) rivalMat.SetColor("_Color", tint);

        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
        {
            string rn = r.gameObject.name.ToLowerInvariant();
            if (rn.Contains("wheel") || rn.Contains("tire") || rn.Contains("glass") || rn.Contains("window"))
                continue;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name.ToLowerInvariant();
                if (mn.Contains("rubber") || mn.Contains("window") || mn.Contains("glass") || mn.Contains("black"))
                    continue;
                mats[i] = rivalMat;
            }
            r.sharedMaterials = mats;
        }
        return clone;
    }

    private void BuildFallbackCar(Transform parent, Color tint)
    {
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(parent, false);
        body.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        body.transform.localScale = new Vector3(2.2f, 1.1f, 4.4f);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(lit);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        body.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private void OnGUI()
    {
        if (_avatars.Count == 0 || Camera.main == null) return;

        if (_tagStyle == null)
        {
            _tagBg = new Texture2D(1, 1);
            _tagBg.SetPixel(0, 0, new Color(0.12f, 0.05f, 0.22f, 0.85f));
            _tagBg.Apply();
            _tagStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _tagBg, textColor = new Color(1f, 0.86f, 0.28f) }
            };
        }

        Camera cam = Camera.main;
        foreach (var av in _avatars.Values)
        {
            if (av.Root == null) continue;
            Vector3 worldTop = av.Root.transform.position + Vector3.up * (3.2f * av.Root.transform.localScale.y);
            Vector3 screenPos = cam.WorldToScreenPoint(worldTop);
            if (screenPos.z <= 0.5f || screenPos.z > 220f) continue;

            float sx = screenPos.x;
            float sy = Screen.height - screenPos.y;
            string label = $"{av.PlayerName}  ({av.Score:N0})";
            GUI.Box(new Rect(sx - 80f, sy - 14f, 160f, 26f), label, _tagStyle);
        }
    }

    private void ClearAllAvatars()
    {
        foreach (var av in _avatars.Values)
        {
            if (av.Root != null) Destroy(av.Root);
        }
        _avatars.Clear();
    }
}

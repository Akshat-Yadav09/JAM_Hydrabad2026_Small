using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// High-performance Carnival visual styler: applies Carnival coloring, GPU-instanced
/// textures, festive lighting, and animated loading text with ZERO per-frame scene scanning.
/// </summary>
public class CarnivalThemeStyler : MonoBehaviour
{
    private static CarnivalThemeStyler _instance;

    private Material _heroStripeMat;
    private Material _patrolCheckerMat;
    private Material _roadFestiveMat;
    private Material[] _buildingPalette;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (_instance != null) return;
        Application.targetFrameRate = 60;
        GameObject host = new GameObject("CarnivalThemeStyler");
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<CarnivalThemeStyler>();
        SceneManager.sceneLoaded += _instance.OnSceneLoaded;
        _instance.InitializeResources();
        _instance.ApplyCarnivalThemeToScene();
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
        ApplyCarnivalThemeToScene();
    }

    private void InitializeResources()
    {
        if (_buildingPalette != null) return;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Texture2D stripesRedWhite = Resources.Load<Texture2D>("CarnivalAssets/carnival_stripes_red_white");
        Texture2D stripesPurpleGold = Resources.Load<Texture2D>("CarnivalAssets/carnival_stripes_purple_gold");
        Texture2D checkerFestive = Resources.Load<Texture2D>("CarnivalAssets/carnival_checker_festive");
        Texture2D roadFestive = Resources.Load<Texture2D>("CarnivalAssets/carnival_road_festive");

        _heroStripeMat = CreateMat(litShader, Color.white, 0.35f, 0.72f, stripesPurpleGold);
        _patrolCheckerMat = CreateMat(litShader, Color.white, 0.25f, 0.65f, checkerFestive);
        _roadFestiveMat = CreateMat(litShader, Color.white, 0.05f, 0.30f, roadFestive);

        _buildingPalette = new[]
        {
            CreateMat(litShader, new Color(0.92f, 0.22f, 0.34f), 0.08f, 0.38f, stripesRedWhite),
            CreateMat(litShader, new Color(1.00f, 0.80f, 0.24f), 0.12f, 0.42f, null),
            CreateMat(litShader, new Color(0.46f, 0.18f, 0.70f), 0.12f, 0.42f, stripesPurpleGold),
            CreateMat(litShader, new Color(0.06f, 0.74f, 0.70f), 0.08f, 0.42f, null),
            CreateMat(litShader, new Color(0.98f, 0.46f, 0.18f), 0.08f, 0.38f, null),
            CreateMat(litShader, new Color(0.98f, 0.92f, 0.82f), 0.05f, 0.35f, stripesRedWhite)
        };
    }

    private Material CreateMat(Shader shader, Color color, float metallic, float smoothness, Texture2D mainTex)
    {
        Material mat = new Material(shader);
        mat.enableInstancing = true;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mainTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
        }
        return mat;
    }

    public void ApplyCarnivalThemeToScene()
    {
        InitializeResources();
        ApplyCarnivalLighting();
        StylePlayerVehiclesInScene();
        StyleAllCarnivalTexts();
    }

    /// <summary>
    /// Called once per pooled city block during loading (zero runtime Update overhead).
    /// </summary>
    public static void StyleTileOnce(GameObject tileRoot)
    {
        if (tileRoot == null) return;
        if (_instance == null) AutoBootstrap();
        _instance.InitializeResources();

        foreach (CarnivalDestroyableSystem destroyable in tileRoot.GetComponentsInChildren<CarnivalDestroyableSystem>(true))
        {
            _instance.StyleDestroyableProp(destroyable.gameObject);
        }

        foreach (MeshRenderer mr in tileRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.gameObject.name.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _instance.StyleRoadRenderer(mr);
            }
        }
    }

    /// <summary>
    /// Called once when a patrol car spawns in CarnivalPatrolLogic.Awake().
    /// </summary>
    public static void StylePatrolOnce(GameObject patrolRoot)
    {
        if (patrolRoot == null) return;
        if (_instance == null) AutoBootstrap();
        _instance.InitializeResources();
        _instance.StylePatrolVehicle(patrolRoot);
    }

    private void ApplyCarnivalLighting()
    {
        foreach (Light light in FindObjectsOfType<Light>())
        {
            if (light.type == LightType.Directional)
            {
                light.color = new Color(1.0f, 0.84f, 0.58f);
                light.intensity = Mathf.Clamp(light.intensity * 1.15f, 1.15f, 1.65f);
            }
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.95f, 0.62f, 0.42f);
        RenderSettings.ambientEquatorColor = new Color(0.68f, 0.28f, 0.48f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.12f, 0.32f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.88f, 0.56f, 0.48f, 1f);
        RenderSettings.fogDensity = 0.0020f;
    }

    private void StylePlayerVehiclesInScene()
    {
        CarnivalVehicleSelector selector = FindObjectOfType<CarnivalVehicleSelector>();
        if (selector != null)
        {
            foreach (Transform child in selector.transform)
            {
                StyleHeroVehicle(child.gameObject);
            }
        }

        GameObject endCar = GameObject.Find("Carnival_4");
        if (endCar != null)
        {
            StyleHeroVehicle(endCar);
        }
    }

    private void StyleHeroVehicle(GameObject carRoot)
    {
        if (carRoot == null) return;

        foreach (Renderer r in carRoot.GetComponentsInChildren<Renderer>(true))
        {
            string rn = r.gameObject.name.ToLowerInvariant();
            if (rn.Contains("wheel") || rn.Contains("tire") || rn.Contains("glass") || rn.Contains("window") || rn.Contains("plate"))
                continue;

            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name.ToLowerInvariant();
                if (mn.Contains("rubber") || mn.Contains("tire") || mn.Contains("window") || mn.Contains("glass") || mn.Contains("black") || mn.Contains("license") || mn.Contains("light"))
                    continue;
                mats[i] = _heroStripeMat;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private void StylePatrolVehicle(GameObject patrolRoot)
    {
        foreach (Renderer r in patrolRoot.GetComponentsInChildren<Renderer>(true))
        {
            string rn = r.gameObject.name.ToLowerInvariant();
            if (rn.Contains("wheel") || rn.Contains("tire") || rn.Contains("glass") || rn.Contains("window"))
                continue;

            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name.ToLowerInvariant();
                if (mn.Contains("rubber") || mn.Contains("window") || mn.Contains("glass") || mn.Contains("light"))
                    continue;
                mats[i] = _patrolCheckerMat;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private void StyleRoadRenderer(MeshRenderer mr)
    {
        Material[] mats = mr.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                mats[i] = _roadFestiveMat;
                changed = true;
            }
        }
        if (changed) mr.sharedMaterials = mats;
    }

    private void StyleDestroyableProp(GameObject prop)
    {
        string lower = prop.name.ToLowerInvariant();
        if (lower.Contains("billboard") || lower.Contains("tree") || lower.Contains("bush") || lower.Contains("road"))
            return;

        bool isBuilding = lower.Contains("store") || lower.Contains("hotel") || lower.Contains("skyscraper") || lower.Contains("building");
        bool isSmallProp = lower.Contains("barrel") || lower.Contains("cone") || lower.Contains("trash") || lower.Contains("bench") || lower.Contains("fence");

        if (!isBuilding && !isSmallProp) return;

        int hash = prop.GetEntityId().GetHashCode() & int.MaxValue;
        Material chosenMat = _buildingPalette[hash % _buildingPalette.Length];

        foreach (Renderer r in prop.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name.ToLowerInvariant();
                if (mn.Contains("window") || mn.Contains("glass")) continue;
                mats[i] = chosenMat;
            }
            r.sharedMaterials = mats;
        }
    }

    private void StyleAllCarnivalTexts()
    {
        foreach (TMP_Text tmp in FindObjectsOfType<TMP_Text>(true))
        {
            if (tmp == null) continue;
            string t = tmp.text ?? "";
            string upper = t.ToUpperInvariant();

            if (upper.Contains("LOADING") || upper.Contains("CARNIVAL") || upper.Contains("THANKS") || upper.Contains("SMASH") || upper.Contains("HIT ME"))
            {
                tmp.enableVertexGradient = true;
                tmp.colorGradient = new VertexGradient(
                    new Color(1.0f, 0.92f, 0.42f, 1f),
                    new Color(1.0f, 0.80f, 0.18f, 1f),
                    new Color(0.95f, 0.24f, 0.36f, 1f),
                    new Color(0.88f, 0.14f, 0.30f, 1f)
                );
                tmp.fontStyle |= FontStyles.Bold;
            }
        }
    }
}

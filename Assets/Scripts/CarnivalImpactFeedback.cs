using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// The thump when you hit things: screen shake, a short freeze on buildings, points that jump out where
/// something broke, and a smash sound that climbs with the combo. Made in code for each gameplay scene, so
/// the numbers to tune are the ones below.
/// </summary>
public class CarnivalImpactFeedback : MonoBehaviour
{
    // How hard each kind of hit shakes the screen, from 0 to 1. The effect grows with the square of this.
    private const float PropShake = 0.4f;
    private const float SolidShake = 0.55f;    // fences, cars, trees
    private const float BuildingShake = 0.9f;
    private const float BlockedShake = 0.6f;   // too big for this car
    private const float CrashShake = 0.75f;    // police ram or hard wall hit
    private const float EffortlessShare = 0.6f; // for things two or more levels below the car

    private const float MaxTilt = 3f;      // degrees
    private const float MaxSlide = 0.35f;  // metres
    private const float ShakeSpeed = 22f;
    private const float ShakeFade = 1.8f;  // strength lost each second

    private const float FreezeSeconds = 0.06f;
    private const float FreezeSpeed = 0.05f;
    private const float FreezeGap = 0.5f;  // so a row of buildings does not stutter

    private const float PopupSeconds = 0.9f;
    private const int MostPopups = 12;

    private const int HighestComboNote = 10; // semitones above the normal sound

    private struct Popup
    {
        public Vector3 at;
        public string text;
        public float born;
        public bool big;
    }

    private static CarnivalImpactFeedback _instance;

    private readonly List<Popup> _popups = new List<Popup>();
    private float _strength;
    private bool _frozen;
    private float _frozenUntil;
    private int _frozenFrame;
    private float _nextFreeze;
    private Camera _shaken;
    private Vector3 _steadyPosition;
    private Quaternion _steadyRotation;
    private GUIStyle _style;

    /// <summary>How hard the screen is shaking now, from 0 to 1.</summary>
    public static float ShakeStrength => _instance != null ? _instance._strength : 0f;

    /// <summary>Pitch for a smash sound: a semitone higher for each smash in the current combo.</summary>
    public static float SmashPitch
    {
        get
        {
            int combo = CarnivalScoreManager.Instance != null ? CarnivalScoreManager.Instance.ComboCount : 0;
            return Mathf.Pow(2f, Mathf.Clamp(combo - 1, 0, HighestComboNote) / 12f);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex == 1)
            new GameObject("CarnivalImpactFeedback").AddComponent<CarnivalImpactFeedback>();
    }

    /// <summary>The player broke, or damaged, something. Call after the score has been added.</summary>
    public static void Smashed(Vector3 at, CarnivalDestroyableSystem.DestructionType type, int requiredLevel, int playerLevel, bool full)
    {
        if (_instance == null)
            return;

        bool building = type == CarnivalDestroyableSystem.DestructionType.Building;
        bool effortless = playerLevel - requiredLevel >= 2;

        float shake = building ? BuildingShake : requiredLevel >= 2 ? SolidShake : PropShake;
        if (!full)
            shake = Mathf.Min(shake, SolidShake);
        if (effortless)
            shake *= EffortlessShare;
        _instance.Shake(shake);

        if (building && full && !effortless)
            _instance.Freeze();

        _instance.PopPoints(at, building);
    }

    /// <summary>The player ran into something too big to damage.</summary>
    public static void Blocked()
    {
        if (_instance != null)
            _instance.Shake(BlockedShake);
    }

    /// <summary>A police ram or a hard crash.</summary>
    public static void Crashed()
    {
        if (_instance != null)
            _instance.Shake(CrashShake);
    }

    private void Awake()
    {
        _instance = this;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += ApplyShake;
        RenderPipelineManager.endCameraRendering += UndoShake;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyShake;
        RenderPipelineManager.endCameraRendering -= UndoShake;
        Unfreeze();
    }

    private void Shake(float strength)
    {
        _strength = Mathf.Max(_strength, Mathf.Clamp01(strength));
    }

    private void Freeze()
    {
        // Never while something else has changed the game speed, such as the pause menu.
        // Timed on the real clock: this is called from the physics step, where Time.unscaledTime lags behind.
        float now = Time.realtimeSinceStartup;
        if (Time.timeScale != 1f || now < _nextFreeze)
            return;

        Time.timeScale = FreezeSpeed;
        _frozen = true;
        _frozenUntil = now + FreezeSeconds;
        _frozenFrame = Time.frameCount;
        _nextFreeze = now + FreezeGap;
    }

    private void Unfreeze()
    {
        if (!_frozen)
            return;

        _frozen = false;
        // Pausing or game over during the freeze takes priority
        if (Mathf.Approximately(Time.timeScale, FreezeSpeed))
            Time.timeScale = 1f;
    }

    private void Update()
    {
        // At least one frame is drawn frozen, even if that frame was a slow one
        if (_frozen && Time.realtimeSinceStartup >= _frozenUntil && Time.frameCount > _frozenFrame + 1)
            Unfreeze();

        if (Time.timeScale > 0f)
            _strength = Mathf.MoveTowards(_strength, 0f, ShakeFade * Mathf.Min(Time.unscaledDeltaTime, 1f / 30f));
    }

    // The camera is only moved while it draws, so the follow code never sees the shake
    private void ApplyShake(ScriptableRenderContext context, Camera cam)
    {
        // The minimap camera is the orthographic one
        if (_strength <= 0f || Time.timeScale <= 0f || cam.cameraType != CameraType.Game || cam.orthographic)
            return;

        float amount = _strength * _strength;
        float time = Time.unscaledTime * ShakeSpeed;
        float Wobble(int line) => Mathf.PerlinNoise(line * 17.3f, time) * 2f - 1f;

        Transform view = cam.transform;
        _shaken = cam;
        _steadyPosition = view.position;
        _steadyRotation = view.rotation;

        view.position += view.rotation * new Vector3(Wobble(1), Wobble(2), 0f) * (MaxSlide * amount);
        view.rotation *= Quaternion.Euler(new Vector3(Wobble(3), Wobble(4), Wobble(5) * 1.5f) * (MaxTilt * amount));
    }

    private void UndoShake(ScriptableRenderContext context, Camera cam)
    {
        if (cam != _shaken)
            return;

        cam.transform.SetPositionAndRotation(_steadyPosition, _steadyRotation);
        _shaken = null;
    }

    private void PopPoints(Vector3 at, bool big)
    {
        // Only if this smash scored
        CarnivalScoreManager score = CarnivalScoreManager.Instance;
        if (score == null || score.LastEventTimestamp != Time.unscaledTime || score.LastEventPoints <= 0)
            return;

        if (_popups.Count >= MostPopups)
            _popups.RemoveAt(0);

        _popups.Add(new Popup { at = at, text = $"+{score.LastEventPoints:N0}", born = Time.realtimeSinceStartup, big = big });
    }

    private void OnGUI()
    {
        if (_popups.Count == 0 || Time.timeScale <= 0f)
            return;

        _popups.RemoveAll(x => Time.realtimeSinceStartup - x.born > PopupSeconds);

        Camera cam = Camera.main;
        if (cam == null)
            return;

        if (_style == null)
            _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = CarnivalFont.ZeroCool, wordWrap = false, clipping = TextClipping.Overflow };

        float screenScale = Screen.height / 720f;
        Matrix4x4 matrix = GUI.matrix;
        foreach (Popup popup in _popups)
        {
            Vector3 screen = cam.WorldToScreenPoint(popup.at);
            if (screen.z <= 0f)
                continue;

            float age = Mathf.Max(0f, Time.realtimeSinceStartup - popup.born);
            // Kept clear of the HUD along the top and bottom
            var point = new Vector2(
                Mathf.Clamp(screen.x, 90f, Screen.width - 90f),
                Mathf.Clamp(Screen.height - screen.y, Screen.height * 0.4f, Screen.height * 0.75f) - age * 70f * screenScale);

            _style.fontSize = Mathf.RoundToInt((popup.big ? 40f : 26f) * screenScale);
            float fade = Mathf.Clamp01((PopupSeconds - age) / 0.35f);
            var box = new Rect(point.x - 160f, point.y - 40f, 320f, 80f);

            // Starts large and settles
            GUIUtility.ScaleAroundPivot(Vector2.one * (1f + 0.7f * Mathf.Clamp01(1f - age / 0.15f)), point);
            _style.normal.textColor = new Color(0.14f, 0.04f, 0.2f, fade);
            GUI.Label(new Rect(box.x + 2f, box.y + 2f, box.width, box.height), popup.text, _style);
            _style.normal.textColor = popup.big ? new Color(1f, 0.55f, 0.2f, fade) : new Color(1f, 0.88f, 0.3f, fade);
            GUI.Label(box, popup.text, _style);
            GUI.matrix = matrix;
        }
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The crowd wants a show: go too long without smashing anything and fuel drains faster until you do.
/// Nothing happens before the first smash of a game.
/// </summary>
public class CarnivalCrowdBoredom : MonoBehaviour
{
    [Tooltip("Seconds without smashing anything before the crowd gets bored.")]
    [SerializeField] private float _patience = 8f;
    [Tooltip("Seconds of warning shown before that.")]
    [SerializeField] private float _warning = 3f;
    [Tooltip("Least extra fuel lost per second while bored. From level 2 the drain simply doubles.")]
    [SerializeField] private float _minimumExtraDrain = 1f;

    private bool _started;
    private float _lastSmash;
    private Texture2D _pixel;
    private GUIStyle _style;

    public bool IsBored => _started && Time.time - _lastSmash > _patience;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A fresh one for each game, gone with the scene
        if (scene.buildIndex == 1)
            new GameObject("CarnivalCrowdBoredom").AddComponent<CarnivalCrowdBoredom>();
    }

    private void Start()
    {
        if (CarnivalScoreManager.Instance != null)
            CarnivalScoreManager.Instance.OnScoreChanged += OnScoreChanged;
    }

    private void OnDestroy()
    {
        if (CarnivalScoreManager.Instance != null)
            CarnivalScoreManager.Instance.OnScoreChanged -= OnScoreChanged;
    }

    // Everything the player smashes scores points
    private void OnScoreChanged(int total, int gained, int multiplier, string label)
    {
        if (gained <= 0)
            return;

        _started = true;
        _lastSmash = Time.time;
    }

    private void Update()
    {
        CarnivalGameManager game = CarnivalGameManager.Instance;
        if (game != null)
            game.ExtraFuelDrain = IsBored ? Mathf.Max(game.BaseFuelDrain, _minimumExtraDrain) : 0f;
    }

    private void OnGUI()
    {
        if (!_started || Time.timeScale <= 0f)
            return;

        float left = _patience - (Time.time - _lastSmash);
        if (left > _warning)
            return;

        if (_style == null)
        {
            _pixel = Texture2D.whiteTexture;
            _style = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, font = CarnivalFont.ZeroCool, wordWrap = false, clipping = TextClipping.Overflow };
            _style.normal.textColor = Color.white;
        }

        bool bored = IsBored;
        string message = bored ? "THE CROWD IS BORED!  SMASH SOMETHING!" : "THE CROWD IS GETTING BORED...";
        Color colour = bored ? Color.Lerp(new Color(1f, 0.25f, 0.3f), Color.white, Mathf.PingPong(Time.time * 3f, 1f))
            : new Color(1f, 0.85f, 0.3f);

        var rect = new Rect(0f, 122f + CarnivalWantedSystem.TopMessageShift, Screen.width, 32f);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), message, _style);
        GUI.color = colour;
        GUI.Label(rect, message, _style);

        // Time left to smash something
        if (!bored)
        {
            var bar = new Rect(Screen.width * 0.5f - 110f, 156f + CarnivalWantedSystem.TopMessageShift, 220f, 8f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(bar, _pixel);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(left / _warning), bar.height), _pixel);
        }

        GUI.color = Color.white;
    }
}

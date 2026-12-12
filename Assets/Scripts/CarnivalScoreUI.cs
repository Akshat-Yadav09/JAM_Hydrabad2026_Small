using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Carnival-styled score HUD and floating damage popups.
/// Uses cached GUIStyles for zero GC lag.
/// </summary>
public class CarnivalScoreUI : MonoBehaviour
{
    private static CarnivalScoreUI _instance;

    private float _displayedScore;

    // Cached styles (allocated once)
    private bool _stylesReady;
    private GUIStyle _scoreStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _goldLabelStyle;
    private GUIStyle _popupStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("CarnivalScoreUI");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CarnivalScoreUI>();
    }

    private void Update()
    {
        if (CarnivalScoreManager.Instance != null)
        {
            _displayedScore = Mathf.MoveTowards(_displayedScore, CarnivalScoreManager.Instance.CurrentScore,
                Mathf.Max(500f, Mathf.Abs(CarnivalScoreManager.Instance.CurrentScore - _displayedScore) * 6f) * Time.unscaledDeltaTime);
        }
    }

    private void EnsureStyles()
    {
        if (_stylesReady) return;
        _stylesReady = true;

        _scoreStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.black }
        };

        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.black }
        };

        _goldLabelStyle = new GUIStyle(_labelStyle)
        {
            normal = { textColor = new Color(1f, 0.84f, 0.28f) }
        };

        _popupStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(1f, 0.86f, 0.22f) }
        };
    }

    private void OnGUI()
    {
        var scoreMgr = CarnivalScoreManager.Instance;
        if (SceneManager.GetActiveScene().buildIndex != 1 || scoreMgr == null) return;

        EnsureStyles();
        Matrix4x4 unscaled = GUI.matrix;
        FitToCardArt();
        DrawGameplayScoreHud(scoreMgr);
        GUI.matrix = unscaled;
    }

    // The card art is a UI Image with the name below. The canvas resizes it with the window, so the text is fitted
    // inside it wherever it is. Without one, the text is drawn at its own fixed size.
    private const string CardArtName = "background for the counter";
    private const float CardFill = 1f; // how much of the image the text may take up
    private RectTransform _cardArt;
    private int _cardArtScene;
    private readonly Vector3[] _cardCorners = new Vector3[4];

    private void FitToCardArt()
    {
        // Searched once per loaded scene: GameObject.Find is too slow to repeat with the city loaded
        int scene = SceneManager.GetActiveScene().handle;
        if (scene != _cardArtScene)
        {
            _cardArtScene = scene;
            GameObject art = GameObject.Find(CardArtName);
            if (art == null) art = GameObject.Find(CardArtName + " "); // the object's name ends in a space
            _cardArt = art != null ? art.transform as RectTransform : null;
        }
        if (_cardArt == null) return;

        _cardArt.GetWorldCorners(_cardCorners); // screen pixels for an overlay canvas, y upwards
        Vector3 bottomLeft = _cardCorners[0], topRight = _cardCorners[2];
        float width = topRight.x - bottomLeft.x, height = topRight.y - bottomLeft.y;

        var card = new Rect(18f, 18f, 275f, 118f); // the area the score text is laid out in
        float scale = Mathf.Min(width / card.width, height / card.height) * CardFill;
        Vector2 centre = new Vector2(bottomLeft.x + width * 0.5f, Screen.height - (bottomLeft.y + height * 0.5f));
        Vector2 offset = centre - card.center * scale;
        GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
    }

    private void DrawGameplayScoreHud(CarnivalScoreManager scoreMgr)
    {
        // Score card at Top-Left (HUD gauges are at Bottom-Right!). No box behind it: its background is art in the scene

        GUI.Label(new Rect(32, 24, 160, 24), "CARNIVAL SCORE", _goldLabelStyle);
        GUI.Label(new Rect(32, 48, 240, 38), Mathf.RoundToInt(_displayedScore).ToString("N0"), _scoreStyle);

        string sub = $"SMASHED: {scoreMgr.ObjectsSmashed}   |   BEST: {scoreMgr.HighScore:N0}";
        GUI.Label(new Rect(32, 88, 250, 22), sub, _labelStyle);

        if (scoreMgr.ComboMultiplier > 1)
        {
            Rect comboRect = new Rect(32, 110, 140, 24);
            GUI.Label(comboRect, $"COMBO x{scoreMgr.ComboMultiplier}!", _goldLabelStyle);
        }

        // Floating damage score popup
        float age = Time.unscaledTime - scoreMgr.LastEventTimestamp;
        if (age >= 0f && age < 1.6f && scoreMgr.LastEventPoints > 0)
        {
            float yLift = age * 28f;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (age / 1.6f)));
            GUI.Label(new Rect(24, 146 - yLift, 380, 32), $"+{scoreMgr.LastEventPoints:N0}  {scoreMgr.LastEventLabel}", _popupStyle);
            GUI.color = prev;
        }
    }
}

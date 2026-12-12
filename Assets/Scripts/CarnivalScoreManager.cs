using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tracks Carnival destruction score, damage combos, objects smashed, and high score.
/// Automatically persists across scenes and notifies the Local Wi-Fi Multiplayer manager.
/// </summary>
public class CarnivalScoreManager : MonoBehaviour
{
    public static CarnivalScoreManager Instance { get; private set; }

    public int CurrentScore { get; private set; }
    public int HighScore { get; private set; }
    public int ObjectsSmashed { get; private set; }
    public int ComboCount { get; private set; }
    public int ComboMultiplier => Mathf.Clamp(1 + (ComboCount / 3), 1, 5);
    public float ComboTimeRemaining { get; private set; }

    public string LastEventLabel { get; private set; } = "";
    public int LastEventPoints { get; private set; }
    public float LastEventTimestamp { get; private set; } = -10f;

    public event Action<int, int, int, string> OnScoreChanged;

    private const float ComboWindowSeconds = 3.5f;
    private const string HighScoreKey = "Carnival_HighScore";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("CarnivalScoreManager");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CarnivalScoreManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Reset score when entering Gameplay fresh (unless a Wi-Fi match already reset it)
        if (scene.buildIndex == 1 && (CarnivalWifiMultiplayer.Instance == null || !CarnivalWifiMultiplayer.Instance.IsConnected))
        {
            ResetScore();
        }
    }

    private void Update()
    {
        if (ComboCount > 0)
        {
            ComboTimeRemaining -= Time.deltaTime;
            if (ComboTimeRemaining <= 0f)
            {
                ComboCount = 0;
                ComboTimeRemaining = 0f;
            }
        }
    }

    public void ResetScore()
    {
        CurrentScore = 0;
        ObjectsSmashed = 0;
        ComboCount = 0;
        ComboTimeRemaining = 0f;
        LastEventLabel = "";
        LastEventPoints = 0;
        OnScoreChanged?.Invoke(CurrentScore, 0, ComboMultiplier, "");
    }

    /// <summary>
    /// Awards score based on destruction type, object tier/level, fragments damaged, and whether it was a full smash.
    /// </summary>
    public void RegisterDamage(CarnivalDestroyableSystem.DestructionType type, int objectLevel, int fragmentsDamaged, bool fullDestruction)
    {
        CarnivalWantedSystem.Instance?.ReportCrime(type, fullDestruction);

        // If a Wi-Fi match has finished, freeze score until next match
        if (CarnivalWifiMultiplayer.Instance != null && CarnivalWifiMultiplayer.Instance.IsMatchFinished)
            return;

        int level = Mathf.Max(1, objectLevel);
        int basePoints;
        string typeLabel;

        switch (type)
        {
            case CarnivalDestroyableSystem.DestructionType.Building:
                basePoints = 400;
                typeLabel = fullDestruction ? "BUILDING SMASH!" : "BUILDING DAMAGE!";
                break;
            case CarnivalDestroyableSystem.DestructionType.CopCar:
                basePoints = 250;
                typeLabel = "PATROL WRECK!";
                break;
            case CarnivalDestroyableSystem.DestructionType.TrafficCar:
                basePoints = 150;
                typeLabel = "CAR CRUSH!";
                break;
            default:
                basePoints = 50;
                typeLabel = "PROP SMASH!";
                break;
        }

        float scale = fullDestruction ? 1.0f : 0.4f;
        int fragmentBonus = Mathf.Max(0, fragmentsDamaged) * 5;
        int rawPoints = Mathf.RoundToInt(basePoints * level * scale) + fragmentBonus;

        ComboCount++;
        ComboTimeRemaining = ComboWindowSeconds;
        int finalPoints = rawPoints * ComboMultiplier;

        CurrentScore += finalPoints;
        if (fullDestruction) ObjectsSmashed++;

        if (CurrentScore > HighScore)
        {
            HighScore = CurrentScore;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
        }

        LastEventLabel = typeLabel;
        LastEventPoints = finalPoints;
        LastEventTimestamp = Time.unscaledTime;

        OnScoreChanged?.Invoke(CurrentScore, finalPoints, ComboMultiplier, typeLabel);
    }

    public void RegisterLevelUpBonus(int newLevel)
    {
        if (CarnivalWifiMultiplayer.Instance != null && CarnivalWifiMultiplayer.Instance.IsMatchFinished)
            return;

        int bonus = 1000 * Mathf.Max(1, newLevel);
        CurrentScore += bonus;
        if (CurrentScore > HighScore)
        {
            HighScore = CurrentScore;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
        }

        LastEventLabel = $"CARNIVAL LEVEL {newLevel} BONUS!";
        LastEventPoints = bonus;
        LastEventTimestamp = Time.unscaledTime;

        OnScoreChanged?.Invoke(CurrentScore, bonus, ComboMultiplier, LastEventLabel);
    }
}

using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Counts the score, combo and high score. Created automatically and kept across scenes.
public class CarnivalScoreManager : MonoBehaviour
{
    private const float ComboWindow = 3.5f;
    private const int SmashesPerComboStep = 3;
    private const int MaxMultiplier = 5;
    // Raise the number to start everyone's high score from 0 again
    private const string HighScoreKey = "Carnival_HighScore_v2";

    public static CarnivalScoreManager Instance { get; private set; }

    public int CurrentScore { get; private set; }
    public int HighScore { get; private set; }
    public int ObjectsSmashed { get; private set; }
    public int ComboCount { get; private set; }
    public int ComboMultiplier => Mathf.Min(1 + ComboCount / SmashesPerComboStep, MaxMultiplier);

    public int LastEventPoints { get; private set; }
    public float LastEventTimestamp { get; private set; } = -10f;

    // total score, points just added, combo multiplier, message
    public event Action<int, int, int, string> OnScoreChanged;

    private float _comboTimeLeft;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (Instance != null) return;

        var holder = new GameObject(nameof(CarnivalScoreManager));
        DontDestroyOnLoad(holder);
        Instance = holder.AddComponent<CarnivalScoreManager>();
    }

    private void Awake()
    {
        HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex == 1) ResetScore();
    }

    private void Update()
    {
        if (ComboCount == 0) return;

        _comboTimeLeft -= Time.deltaTime;
        if (_comboTimeLeft <= 0f) ComboCount = 0;
    }

    public void ResetScore()
    {
        CurrentScore = 0;
        ObjectsSmashed = 0;
        ComboCount = 0;
        LastEventPoints = 0;
        OnScoreChanged?.Invoke(0, 0, ComboMultiplier, "");
    }

    public void RegisterDamage(CarnivalDestroyableSystem.DestructionType type, int objectLevel, int fragmentsDamaged, bool fullDestruction)
    {
        CarnivalWantedSystem.Instance?.ReportCrime(type, fullDestruction);

        ComboCount++;
        _comboTimeLeft = ComboWindow;
        if (fullDestruction) ObjectsSmashed++;

        float damageScale = fullDestruction ? 1f : 0.4f;
        int points = Mathf.RoundToInt(BasePoints(type) * Mathf.Max(1, objectLevel) * damageScale)
                     + Mathf.Max(0, fragmentsDamaged) * 5;

        AddPoints(points * ComboMultiplier, Message(type, fullDestruction));
    }

    public void RegisterLevelUpBonus(int newLevel)
    {
        AddPoints(1000 * Mathf.Max(1, newLevel), $"CARNIVAL LEVEL {newLevel} BONUS!");
    }

    private void AddPoints(int points, string message)
    {
        CurrentScore += points;
        if (CurrentScore > HighScore)
        {
            HighScore = CurrentScore;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
        }

        LastEventPoints = points;
        LastEventTimestamp = Time.unscaledTime;
        OnScoreChanged?.Invoke(CurrentScore, points, ComboMultiplier, message);
    }

    private static int BasePoints(CarnivalDestroyableSystem.DestructionType type)
    {
        switch (type)
        {
            case CarnivalDestroyableSystem.DestructionType.Building: return 400;
            case CarnivalDestroyableSystem.DestructionType.CopCar: return 250;
            case CarnivalDestroyableSystem.DestructionType.TrafficCar: return 150;
            default: return 50;
        }
    }

    private static string Message(CarnivalDestroyableSystem.DestructionType type, bool fullDestruction)
    {
        switch (type)
        {
            case CarnivalDestroyableSystem.DestructionType.Building:
                return fullDestruction ? "BUILDING SMASH!" : "BUILDING DAMAGE!";
            case CarnivalDestroyableSystem.DestructionType.CopCar: return "PATROL WRECK!";
            case CarnivalDestroyableSystem.DestructionType.TrafficCar: return "CAR CRUSH!";
            default: return "PROP SMASH!";
        }
    }
}

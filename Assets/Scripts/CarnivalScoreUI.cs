using TMPro;
using UnityEngine;

// Shows the score on the Canvas. Put it on the score card and drag the texts into its slots.
public class CarnivalScoreUI : MonoBehaviour
{
    [SerializeField] private TMP_Text _score;
    [SerializeField] private TMP_Text _highScore;
    [SerializeField] private TMP_Text _smashed;
    [SerializeField] private TMP_Text _combo;
    [SerializeField] private TMP_Text _popup;

    [SerializeField] private float _popupSeconds = 1.6f;
    [SerializeField] private float _popupRise = 45f;

    private CarnivalScoreManager _manager;
    private float _shownScore;
    private int _shownMultiplier;
    private float _popupTimeLeft;
    private Vector2 _popupStart;

    private void Start()
    {
        _manager = CarnivalScoreManager.Instance;
        _manager.OnScoreChanged += OnScoreChanged;

        if (_popup != null)
        {
            _popupStart = _popup.rectTransform.anchoredPosition;
            _popup.text = "";
        }

        _shownScore = _manager.CurrentScore;
        SetText(_score, _shownScore.ToString("N0"));
        ShowTotals();
        ShowCombo();
    }

    private void OnDestroy()
    {
        if (_manager != null) _manager.OnScoreChanged -= OnScoreChanged;
    }

    private void Update()
    {
        CountUp();
        if (_manager.ComboMultiplier != _shownMultiplier) ShowCombo();
        MovePopup();
    }

    private void OnScoreChanged(int score, int points, int multiplier, string message)
    {
        ShowTotals();

        if (points <= 0 || _popup == null) return;
        _popup.text = $"+{points:N0}  {message}";
        _popupTimeLeft = _popupSeconds;
    }

    // The number runs up to the new score instead of jumping
    private void CountUp()
    {
        int target = _manager.CurrentScore;
        if (_shownScore == target) return;

        float speed = Mathf.Max(500f, Mathf.Abs(target - _shownScore) * 6f);
        _shownScore = Mathf.MoveTowards(_shownScore, target, speed * Time.unscaledDeltaTime);
        SetText(_score, Mathf.RoundToInt(_shownScore).ToString("N0"));
    }

    private void ShowTotals()
    {
        // Numbers only: the "BEST" and "SMASHED" words are their own texts on the card
        SetText(_highScore, _manager.HighScore.ToString("N0"));
        SetText(_smashed, _manager.ObjectsSmashed.ToString("N0"));
    }

    private void ShowCombo()
    {
        _shownMultiplier = _manager.ComboMultiplier;
        SetText(_combo, _shownMultiplier > 1 ? $"COMBO x{_shownMultiplier}!" : "");
    }

    private void MovePopup()
    {
        if (_popup == null || _popupTimeLeft <= 0f) return;

        _popupTimeLeft -= Time.unscaledDeltaTime;
        float left = Mathf.Clamp01(_popupTimeLeft / _popupSeconds);
        _popup.alpha = left;
        _popup.rectTransform.anchoredPosition = _popupStart + Vector2.up * (_popupRise * (1f - left));
    }

    private static void SetText(TMP_Text label, string words)
    {
        if (label != null) label.text = words;
    }
}

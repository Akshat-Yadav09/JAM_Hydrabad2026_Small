using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CarnivalGameOverController : MonoBehaviour
{
    public GameObject grayBg;

    public GameObject gameoverScreen;

    private void Awake()
    {
        Time.timeScale = 1f;
    }

    public void RestartLevel()
    {
        SceneManager.LoadScene(1);
    }


    private bool _messageChosen;
    private bool _over;

    // Once, when the run ends: the music and the car fall silent and the effect plays
    private void EndRun()
    {
        _over = true;
        if (CarnivalAudioManager.Instance != null)
            CarnivalAudioManager.Instance.StopForGameOver();
        if (gameoverScreen != null)
            CarnivalGameOverFx.Play(gameoverScreen,
                CarnivalWantedSystem.Instance != null && CarnivalWantedSystem.Instance.Busted);
    }

    // Under GameOverMenu: "Image" is the empty fuel can and "GameOver" the old busted picture. Both are hidden:
    // the title is written where the can was and the run's results where the picture was, in the ZeroCool font.
    private void ChooseMessage()
    {
        if (_messageChosen || gameoverScreen == null) return;
        _messageChosen = true;

        Transform menu = gameoverScreen.transform;
        var fuelCan = menu.Find("Image") as RectTransform;
        var bustedArt = menu.Find("GameOver") as RectTransform;
        if (fuelCan == null || bustedArt == null) return;

        bool busted = CarnivalWantedSystem.Instance != null && CarnivalWantedSystem.Instance.Busted;
        var title = MakeText(fuelCan, busted ? "BUSTED!" : "OUT OF FUEL!");
        // The can is narrow, so the title gets at least the width of the old picture
        title.rectTransform.sizeDelta = new Vector2(Mathf.Max(fuelCan.sizeDelta.x, bustedArt.sizeDelta.x), fuelCan.sizeDelta.y);
        // The same yellow-to-red fade as the ending screen's title
        title.color = Color.white;
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(new Color(1f, 0.92f, 0.42f), new Color(1f, 0.8f, 0.18f),
            new Color(0.95f, 0.24f, 0.36f), new Color(0.88f, 0.14f, 0.3f));

        CarnivalScoreManager score = CarnivalScoreManager.Instance;
        // Counts neither loading nor pauses, as the game's clock stands still for both
        int seconds = Mathf.FloorToInt(Time.timeSinceLevelLoad);
        var results = MakeText(bustedArt,
            $"SCORE  {(score != null ? score.CurrentScore : 0):N0}\n" +
            $"HIGH SCORE  {(score != null ? score.HighScore : 0):N0}\n" +
            $"TIME  {seconds / 60}:{seconds % 60:00}");
        results.color = new Color(1f, 0.93f, 0.7f);

        fuelCan.gameObject.SetActive(false);
        bustedArt.gameObject.SetActive(false);
    }

    // A line of game over text that takes the given object's place on screen
    private static TextMeshProUGUI MakeText(RectTransform place, string words)
    {
        var text = new GameObject("GameOverText", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        var rect = text.rectTransform;
        rect.SetParent(place.parent, false);
        rect.SetSiblingIndex(place.GetSiblingIndex());
        rect.anchorMin = place.anchorMin;
        rect.anchorMax = place.anchorMax;
        rect.pivot = place.pivot;
        rect.anchoredPosition = place.anchoredPosition;
        rect.sizeDelta = place.sizeDelta;
        rect.localScale = place.localScale;

        var font = Resources.Load<TMP_FontAsset>("ZeroCool SDF");
        if (font != null) text.font = font;
        text.text = words;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.fontSizeMax = 200f;
        text.outlineColor = new Color32(45, 15, 65, 255);
        text.outlineWidth = 0.25f;
        text.raycastTarget = false;
        return text;
    }

    private void Update()
    {
        if (CarnivalGameManager.Instance.CurrentFuelAmount <= 0)
        {
            grayBg?.SetActive(true);
            gameoverScreen?.SetActive(true);
            ChooseMessage();
            Time.timeScale = 0f;
            if (!_over)
                EndRun();
 
        }
    }
}

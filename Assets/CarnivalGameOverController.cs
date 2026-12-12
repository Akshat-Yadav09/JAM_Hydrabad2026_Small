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

    // Under GameOverMenu: "GameOver" is the busted art and "Image" the empty fuel can. Add an object named
    // "OutOfFuel" (an image or a text) to replace the text made here for an empty tank.
    private void ChooseMessage()
    {
        if (_messageChosen || gameoverScreen == null) return;
        _messageChosen = true;

        bool busted = CarnivalWantedSystem.Instance != null && CarnivalWantedSystem.Instance.Busted;
        Transform menu = gameoverScreen.transform;
        Transform bustedArt = menu.Find("GameOver");
        Transform fuelCan = menu.Find("Image");
        Transform outOfFuel = menu.Find("OutOfFuel");
        if (outOfFuel == null && !busted && bustedArt != null)
            outOfFuel = MakeOutOfFuelText((RectTransform)bustedArt);

        if (bustedArt != null) bustedArt.gameObject.SetActive(busted);
        if (fuelCan != null) fuelCan.gameObject.SetActive(!busted);
        if (outOfFuel != null) outOfFuel.gameObject.SetActive(!busted);
    }

    // Takes the busted art's place on screen
    private static Transform MakeOutOfFuelText(RectTransform place)
    {
        var text = new GameObject("OutOfFuel", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        var rect = text.rectTransform;
        rect.SetParent(place.parent, false);
        rect.SetSiblingIndex(place.GetSiblingIndex());
        rect.anchorMin = place.anchorMin;
        rect.anchorMax = place.anchorMax;
        rect.pivot = place.pivot;
        rect.anchoredPosition = place.anchoredPosition;
        rect.sizeDelta = place.sizeDelta;
        rect.localScale = place.localScale;

        text.text = "OUT OF FUEL!\n<size=60%>TRY AGAIN!</size>";
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(1f, 0.91f, 0.62f);
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.fontSizeMax = 200f;
        text.outlineColor = new Color32(45, 15, 65, 255);
        text.outlineWidth = 0.25f;
        text.raycastTarget = false;
        return rect;
    }

    private void Update()
    {
        if (CarnivalGameManager.Instance.CurrentFuelAmount <= 0)
        {
            grayBg?.SetActive(true);
            gameoverScreen?.SetActive(true);
            ChooseMessage();
            Time.timeScale = 0f;
 
        }
    }
}

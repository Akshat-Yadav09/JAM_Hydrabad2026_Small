using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CarnivalPauseController : MonoBehaviour
{
    [SerializeField] RectTransform pauseMenu;
    [SerializeField] RectTransform pauseMenu2;
    [SerializeField] TMP_Text _debreeCountText;
    [SerializeField] Slider _debreeSlider;
    [SerializeField] GameObject StatusPanelUI;
    [SerializeField] GameObject grayBg;
    [SerializeField] GameObject _layout;

    bool _isPaused = false;

    /// <summary>Whether the pause menu is open. Time also stands still while loading and on game over.</summary>
    public static bool IsPaused { get; private set; }

    private void OnDestroy()
    {
        IsPaused = false;
    }

    private void Start()
    {
        CarnivalFont.Apply(_debreeCountText);
        _debreeSlider.value = CarnivalDebris.MaxDebrieLimitor;      //Sync
        SetMusicVolume(0.8f);
        SetSfxVolume(0.6f);
    }
    // Update is called once per frame
    void Update()
    {
        // Pause Check
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7))
        {
            TogglePause();
        }
    }

    // Used by Esc, the controller's Start button and the on-screen pause button
    public void TogglePause()
    {
        // A clicked button stays selected, and Space (drift) or Enter would then press it again
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (_isPaused)
            ContinueGame();
        else if (Time.timeScale > 0f) // not while loading or on the game over screen
            PauseGame();
    }

    void PauseGame()
    {
        _isPaused = true;
        IsPaused = true;
        Time.timeScale = 0;
        if (grayBg) grayBg.SetActive(true);
        if (StatusPanelUI) StatusPanelUI.SetActive(false);
        if (pauseMenu) pauseMenu.gameObject.SetActive(true);
        if (pauseMenu2) pauseMenu2.gameObject.SetActive(true);
        if (_layout) _layout.SetActive(true);
    }

    public void Unstuck()
    {
        ContinueGame();

        CarnivalVehicleController vehicle = CarnivalGameManager.Instance.GetActiveVehicle();
        if (vehicle == null)
            return;

        vehicle.CallUnstuck();
    }

    public void ContinueGame()
    {
        _isPaused = false;
        IsPaused = false;
        Time.timeScale = 1;
        if (grayBg) grayBg.SetActive(false);
        if (StatusPanelUI) StatusPanelUI.SetActive(true);
        if (pauseMenu) pauseMenu.gameObject.SetActive(false);
        if (pauseMenu2) pauseMenu2.gameObject.SetActive(false);
        if (_layout) _layout.SetActive(false);
    }

    public void SetMusicVolume(float value)
    {
        float log_value = (value <= 0f) ? -120f : Mathf.Log10(value) * 20;
        CarnivalAudioManager.Instance.SetVolume(CarnivalAudioManager.PauseMenuVolume.music, log_value);
    }

    public void SetSfxVolume(float value)
    {
        float log_value = (value <= 0f) ? -120f : Mathf.Log10(value) * 20;
        CarnivalAudioManager.Instance.SetVolume(CarnivalAudioManager.PauseMenuVolume.sfx, log_value);
    }
    public void SetMaxDebreeCount(float value)
    {
        CarnivalDebris.MaxDebrieLimitor = (int)value;
        _debreeCountText.text= CarnivalDebris.MaxDebrieLimitor.ToString();
    }

    // The Exit button: back to the main menu
    public void QuitGame()
    {
        _isPaused = false;
        Time.timeScale = 1;
        SceneManager.LoadScene(0); // MainMenu
    }
}

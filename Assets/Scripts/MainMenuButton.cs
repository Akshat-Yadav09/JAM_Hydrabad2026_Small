using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
[RequireComponent(typeof(AudioSource))]
public class MainMenuButton : MonoBehaviour, IPointerEnterHandler
{
    public enum ActionType
    {
        LoadNextScene,
        LoadSceneByName,
        QuitGame,
        OpenPanel,
        ClosePanel,
        TogglePanel,
        SoundOnly
    }

    [Header("Action")]
    [SerializeField] private ActionType action = ActionType.LoadNextScene;
    [SerializeField] private string sceneName = "Carnival_Gameplay";
    [SerializeField] private GameObject targetPanel;

    [Header("Sounds")]
    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip clickSound;
    [Range(0f, 1f)]
    [SerializeField] private float hoverVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = 1f;

    // A button with its own clip keeps it instead of the one in the audio manager
    public bool HasHoverSound => hoverSound != null;
    public bool HasClickSound => clickSound != null;

    private Button _button;
    private AudioSource _audioSource;
    private bool _isTriggered;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;

        _button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(HandleClick);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_isTriggered || !_button.interactable || hoverSound == null)
            return;

        _audioSource.PlayOneShot(hoverSound, hoverVolume);
    }

    private void HandleClick()
    {
        if (_isTriggered)
            return;

        if (clickSound != null)
            _audioSource.PlayOneShot(clickSound, clickVolume);

        switch (action)
        {
            case ActionType.SoundOnly:
                return;

            case ActionType.OpenPanel:
                if (targetPanel != null) targetPanel.SetActive(true);
                return;

            case ActionType.ClosePanel:
                if (targetPanel != null) targetPanel.SetActive(false);
                return;

            case ActionType.TogglePanel:
                if (targetPanel != null) targetPanel.SetActive(!targetPanel.activeSelf);
                return;
        }

        _isTriggered = true;
        _button.interactable = false;

        float delay = clickSound != null ? clickSound.length : 0f;
        StartCoroutine(ExecuteAfterSound(delay));
    }

    private IEnumerator ExecuteAfterSound(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        switch (action)
        {
            case ActionType.LoadNextScene:
                int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
                if (nextIndex > 0 && nextIndex < SceneManager.sceneCountInBuildSettings)
                    SceneManager.LoadScene(nextIndex);
                else
                    SceneManager.LoadScene(sceneName);
                break;

            case ActionType.LoadSceneByName:
                SceneManager.LoadScene(sceneName);
                break;

            case ActionType.QuitGame:
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
                break;
        }
    }
}

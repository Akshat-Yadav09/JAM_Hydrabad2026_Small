using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Plays the audio manager's hover and click sounds for one button. The manager adds it to every button.
/// </summary>
[RequireComponent(typeof(Button))]
public class CarnivalButtonSounds : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerClickHandler, ISubmitHandler
{
    private Button _button;
    private MainMenuButton _menuButton;
    private bool _wasUsable;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _menuButton = GetComponent<MainMenuButton>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (CarnivalAudioManager.Instance != null && _button.IsInteractable() && (_menuButton == null || !_menuButton.HasHoverSound))
            CarnivalAudioManager.Instance.PlayButtonHover();
    }

    // Noted before the click, as the button's own action may switch it off
    public void OnPointerDown(PointerEventData eventData)
    {
        _wasUsable = _button.IsInteractable();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_wasUsable && eventData.button == PointerEventData.InputButton.Left)
            Click();
    }

    // Enter or a controller button on the selected button
    public void OnSubmit(BaseEventData eventData)
    {
        Click();
    }

    private void Click()
    {
        if (CarnivalAudioManager.Instance != null && (_menuButton == null || !_menuButton.HasClickSound))
            CarnivalAudioManager.Instance.PlayButtonClick();
    }
}

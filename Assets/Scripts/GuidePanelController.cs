using UnityEngine;

/// <summary>
/// Opens and closes the "guide" UI GameObject from button OnClick events.
/// </summary>
public class GuidePanelController : MonoBehaviour
{
    [SerializeField] private GameObject guide;

    public void OpenGuide()
    {
        if (guide != null)
            guide.SetActive(true);
    }

    public void CloseGuide()
    {
        if (guide != null)
            guide.SetActive(false);
    }
}

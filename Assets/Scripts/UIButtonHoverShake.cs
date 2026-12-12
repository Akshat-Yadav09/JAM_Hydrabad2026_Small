using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Performant hover-jiggle effect for UI buttons.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIButtonHoverShake : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Shake Settings")]
    [SerializeField] private float positionAmount = 8f;
    [SerializeField] private float rotationAmount = 3f;
    [SerializeField] private float speed = 45f;
    [SerializeField] private float hoverScale = 1.06f;

    private RectTransform _rectTransform;
    private Selectable _selectable;
    private Vector2 _originalAnchoredPos;
    private Quaternion _originalRotation;
    private Vector3 _originalScale;
    private float _hoverTime;
    private bool _isHovering;

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        _selectable = GetComponent<Selectable>();
        _originalAnchoredPos = _rectTransform.anchoredPosition;
        _originalRotation = _rectTransform.localRotation;
        _originalScale = _rectTransform.localScale;
    }

    private void OnDisable()
    {
        StopShake();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_selectable != null && !_selectable.interactable)
            return;

        if (!_isHovering)
        {
            _originalAnchoredPos = _rectTransform.anchoredPosition;
            _originalRotation = _rectTransform.localRotation;
            _originalScale = _rectTransform.localScale;
        }

        _isHovering = true;
        _hoverTime = 0f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopShake();
    }

    private void Update()
    {
        if (!_isHovering)
            return;

        if (_selectable != null && !_selectable.interactable)
        {
            StopShake();
            return;
        }

        _hoverTime += Time.unscaledDeltaTime * speed;

        float offsetX = Mathf.Sin(_hoverTime) * positionAmount;
        float offsetY = Mathf.Cos(_hoverTime * 1.3f) * (positionAmount * 0.6f);
        float angleZ = Mathf.Sin(_hoverTime * 1.7f) * rotationAmount;

        _rectTransform.anchoredPosition = _originalAnchoredPos + new Vector2(offsetX, offsetY);
        _rectTransform.localRotation = _originalRotation * Quaternion.Euler(0f, 0f, angleZ);
        _rectTransform.localScale = _originalScale * hoverScale;
    }

    private void StopShake()
    {
        if (!_isHovering)
            return;

        _isHovering = false;

        if (_rectTransform != null)
        {
            _rectTransform.anchoredPosition = _originalAnchoredPos;
            _rectTransform.localRotation = _originalRotation;
            _rectTransform.localScale = _originalScale;
        }
    }
}

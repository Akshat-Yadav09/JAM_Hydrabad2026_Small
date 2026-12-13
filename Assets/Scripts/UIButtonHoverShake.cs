using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UI button motion: a gentle grow-and-shrink while waiting, and a jiggle while hovered.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIButtonHoverShake : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Shake Settings")]
    [SerializeField] private float positionAmount = 8f;
    [SerializeField] private float rotationAmount = 3f;
    [SerializeField] private float speed = 45f;
    [SerializeField] private float hoverScale = 1.06f;

    [Header("Idle Pulse (before hover)")]
    [SerializeField] private float pulseAmount = 0.03f;
    [SerializeField] private float pulseSpeed = 2.5f;

    // Picked once per button, so that they do not all move together
    private float _pulseAmount;
    private float _pulseSpeed;
    private float _pulsePhase;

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

        _pulseAmount = pulseAmount * Random.Range(0.6f, 1.4f);
        _pulseSpeed = pulseSpeed * Random.Range(0.7f, 1.3f);
        _pulsePhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void OnDisable()
    {
        StopShake();
        if (_rectTransform != null) _rectTransform.localScale = _originalScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_selectable != null && !_selectable.interactable)
            return;

        if (!_isHovering)
        {
            _originalAnchoredPos = _rectTransform.anchoredPosition;
            _originalRotation = _rectTransform.localRotation;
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
        if (_selectable != null && !_selectable.interactable)
        {
            StopShake();
            _rectTransform.localScale = _originalScale;
            return;
        }

        if (!_isHovering)
        {
            // Unscaled time, so that it also moves in the pause menu
            float pulse = Mathf.Sin(Time.unscaledTime * _pulseSpeed + _pulsePhase);
            _rectTransform.localScale = _originalScale * (1f + pulse * _pulseAmount);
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

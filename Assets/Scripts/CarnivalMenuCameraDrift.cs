using UnityEngine;

// Slowly sways the camera around where it was placed. Put it on the main menu's camera.
public class CarnivalMenuCameraDrift : MonoBehaviour
{
    [Tooltip("How far the camera moves sideways and up and down, in metres.")]
    [SerializeField] private float _sway = 0.3f;

    [Tooltip("How far the camera turns, in degrees.")]
    [SerializeField] private float _turn = 1.5f;

    [SerializeField] private float _speed = 0.35f;

    private Vector3 _startPosition;
    private Quaternion _startRotation;

    private void Start()
    {
        _startPosition = transform.localPosition;
        _startRotation = transform.localRotation;
    }

    private void Update()
    {
        float time = Time.unscaledTime * _speed;

        // Different rates, so the path does not repeat in an obvious loop
        float across = Mathf.Sin(time);
        float up = Mathf.Sin(time * 0.7f);

        transform.localPosition = _startPosition + _startRotation * new Vector3(across * _sway, up * _sway * 0.5f, 0f);
        transform.localRotation = _startRotation * Quaternion.Euler(-up * _turn * 0.5f, -across * _turn, 0f);
    }
}

using System.Collections;
using UnityEngine;

/// <summary>
/// Plays looping 2D background music/ambience for the Main Menu.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MenuBackgroundMusic : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip backgroundClip;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.5f;
    [SerializeField] private float fadeInSeconds = 0.5f;

    [Header("Options")]
    [SerializeField] private bool keepPlayingAcrossScenes = false;

    private static MenuBackgroundMusic _instance;
    private AudioSource _audioSource;

    private void Awake()
    {
        if (keepPlayingAcrossScenes)
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0f;
        _audioSource.clip = backgroundClip;
    }

    private void Start()
    {
        if (backgroundClip == null)
            return;

        if (fadeInSeconds > 0f)
        {
            _audioSource.volume = 0f;
            _audioSource.Play();
            StartCoroutine(FadeIn());
        }
        else
        {
            _audioSource.volume = volume;
            _audioSource.Play();
        }
    }

    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < fadeInSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            _audioSource.volume = Mathf.Lerp(0f, volume, elapsed / fadeInSeconds);
            yield return null;
        }
        _audioSource.volume = volume;
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public struct SingleSfx {
    public String name;
    public AudioClip clip;
}

public class CarnivalAudioManager : MonoBehaviour
{
    [SerializeField] public AudioMixer mixer;
    [SerializeField] bool logMessages = false;

    double nextEventTime = Double.PositiveInfinity;
    // When the pending level-up is due, on the same clock as the music
    double upgradeTime = Double.PositiveInfinity;

    public AudioSource music_1_start;
    public AudioSource music_1_main;
    public AudioSource music_1_loopback;

    public AudioSource music_2_start;
    public AudioSource music_2_main_a;
    public AudioSource music_2_main_b;
    public AudioSource music_2_main_c;
    public AudioSource music_2_loopback;
    public AudioSource music_2_end_a;
    public AudioSource music_2_end_b;
    public AudioSource music_2_end_c;

    public AudioSource music_3_start;
    public AudioSource music_3_main_a;
    public AudioSource music_3_main_b;
    public AudioSource music_3_main_c;
    public AudioSource music_3_loopback;
    public AudioSource music_3_end_a;
    public AudioSource music_3_end_b;
    public AudioSource music_3_end_c;

    public AudioSource music_4_start;
    public AudioSource music_4_main_a;
    public AudioSource music_4_main_b;
    public AudioSource music_4_main_c;
    public AudioSource music_4_loopback;
    public AudioSource music_4_end_a;
    public AudioSource music_4_end_b;
    public AudioSource music_4_end_c;

    public AudioSource music_5_main;

    public GameObject singleSfxPlayerPrefab;
    public GameObject singleSfxContainer;

    public List<SingleSfx> singleSfxs;
    public AudioClip policeSfx;
    public AudioClip policeSfxWithVoice;

    // Drag clips into these on Assets/Prefabs/music_sfx_manager.prefab. An empty slot changes nothing.
    [Header("Car")]
    [SerializeField] AudioClip carAccelerationSound;
    [SerializeField, Range(0f, 1f)] float carAccelerationVolume = 0.7f;

    [Header("Music")]
    [SerializeField] AudioClip mainMenuMusic;
    [SerializeField, Range(0f, 1f)] float mainMenuMusicVolume = 0.6f;
    [Tooltip("Plays during the game in place of the level music")]
    [SerializeField] AudioClip gameplayMusic;
    [SerializeField, Range(0f, 1f)] float gameplayMusicVolume = 0.6f;
    [Tooltip("Speed of the gameplay music while paused (1 = normal)")]
    [SerializeField, Range(0.3f, 1f)] float pausedMusicSpeed = 0.75f;
    [Tooltip("Loudness of the music while paused, compared with normal")]
    [SerializeField, Range(0f, 1f)] float pausedMusicVolume = 0.4f;

    [Header("Low fuel")]
    [SerializeField] AudioClip lowFuelSound;
    [SerializeField, Range(0f, 1f)] float lowFuelVolume = 1f;
    [Tooltip("The warning repeats while the tank is below this share")]
    [SerializeField, Range(0f, 1f)] float lowFuelLevel = 0.25f;

    [Header("All buttons")]
    [SerializeField] AudioClip buttonHoverSound;
    [SerializeField, Range(0f, 1f)] float buttonHoverVolume = 0.7f;
    [SerializeField] AudioClip buttonClickSound;
    [SerializeField, Range(0f, 1f)] float buttonClickVolume = 1f;

    // Scenes by build index
    const int MenuScene = 0, GameplayScene = 1;

    AudioSource[] _levelMusic;
    float[] _levelMusicVolumes;
    AudioSource _ownMusic, _engine, _lowFuel;
    CarnivalVehicleController _car;
    float _pauseAmount;
    // 1 while playing; falls to 0 on game over, after which the music is stopped
    float _musicFade = 1f;
    bool _gameOver;
    // Outlives the scene, so a click is still heard when the button loads another one
    static AudioSource _buttonSource;

    bool requestingCarChange = false;
    int currentMusic = 0;
    char currentMusicPart = '?';

    float lastPolice = float.NegativeInfinity;
    float lastPoliceWithVoice = float.NegativeInfinity;

    public static CarnivalAudioManager Instance { get; private set; }


    // Update is called once per frame
    void Update()
    {
        //DEBUG
        //if(Input.GetKeyDown(KeyCode.Space)){
        //    PlaySingleSfx(gameObject);
        //}
        /*
        if(Input.GetKeyDown(KeyCode.RightArrow)){
            RequestCarUpgrade();
        }*/

        double time = AudioSettings.dspTime;
        if(time + 0.3d >= nextEventTime){
            ChooseNextAudio();
        }

        UpdateMusicLoudness();
        UpdateCarSounds();

        // The music keeps playing while paused, so a level-up that fell due then happens on resume
        if(time >= upgradeTime && Time.timeScale > 0f){
            upgradeTime = Double.PositiveInfinity;
            TriggerUpgrade();
        }
    }

    // Set in Awake so that other objects can use Instance from their Start
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
    }

    private void Start()
    {
        if (Instance != this)
            return;

        SetUpOwnSounds();
        AddButtonSounds();

        if (gameObject.scene.buildIndex == MenuScene)
            return;

        StartMusic(1);
        Debug.Log("StartMusic was called here by " + gameObject.name);
    }

    // The menu scene has no audio manager of its own, so one is made for it
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AddToMenu()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.buildIndex != MenuScene || Instance != null)
                return;

            var prefab = Resources.Load<GameObject>("CarnivalMenuAudio");
            if (prefab != null)
                Instantiate(prefab);
        };
    }

    void SetUpOwnSounds()
    {
        // Taken before adding any sources of our own
        _levelMusic = GetComponentsInChildren<AudioSource>(true);
        _levelMusicVolumes = _levelMusic.Select(source => source.volume).ToArray();

        int scene = gameObject.scene.buildIndex;
        if (scene == MenuScene && mainMenuMusic != null)
        {
            _ownMusic = MakeLoop(mainMenuMusic, "Music", mainMenuMusicVolume);
            _ownMusic.Play();
        }
        else if (scene == GameplayScene)
        {
            if (gameplayMusic != null)
            {
                _ownMusic = MakeLoop(gameplayMusic, "Music", gameplayMusicVolume);
                _ownMusic.Play();
                // Muted, not stopped: level-ups are timed by this music
                foreach (AudioSource source in _levelMusic)
                    source.mute = true;
            }
            if (carAccelerationSound != null)
            {
                _engine = MakeLoop(carAccelerationSound, "Sfx", 0f);
                _engine.Play();
            }
            if (lowFuelSound != null)
                _lowFuel = MakeLoop(lowFuelSound, "Sfx", lowFuelVolume);
        }
    }

    AudioSource MakeLoop(AudioClip clip, string mixerGroup, float volume)
    {
        var source = new GameObject(clip.name).AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;
        source.priority = 0;
        source.outputAudioMixerGroup = MixerGroup(mixerGroup);
        return source;
    }

    AudioMixerGroup MixerGroup(string groupName)
    {
        return mixer != null ? mixer.FindMatchingGroups(groupName).FirstOrDefault() : null;
    }

    // Music turns softer while paused. Only our own track also slows down: slowing the level
    // music would knock its scheduled parts, and so the level-ups, out of time.
    void UpdateMusicLoudness()
    {
        if (_levelMusic == null)
            return;

        _pauseAmount = Mathf.MoveTowards(_pauseAmount, CarnivalPauseController.IsPaused ? 1f : 0f, Time.unscaledDeltaTime / 0.6f);
        if (_gameOver && _musicFade > 0f)
        {
            _musicFade = Mathf.MoveTowards(_musicFade, 0f, Time.unscaledDeltaTime / GameOverFadeSeconds);
            if (_musicFade == 0f)
                StopAllMusic();
        }
        float loudness = Mathf.Lerp(1f, pausedMusicVolume, _pauseAmount) * _musicFade;

        for (int i = 0; i < _levelMusic.Length; i++)
            _levelMusic[i].volume = _levelMusicVolumes[i] * loudness;

        if (_ownMusic != null && gameObject.scene.buildIndex == GameplayScene)
        {
            _ownMusic.volume = gameplayMusicVolume * loudness;
            // Winds down like a stopping record on game over
            _ownMusic.pitch = Mathf.Lerp(1f, pausedMusicSpeed, _pauseAmount) * Mathf.Lerp(0.5f, 1f, _musicFade);
        }
    }

    const float GameOverFadeSeconds = 1.2f;

    /// <summary>Fades the music out and stops it, along with the car and the police sirens.</summary>
    public void StopForGameOver()
    {
        _gameOver = true;
        // No level-up or further music parts from here on
        nextEventTime = Double.PositiveInfinity;
        upgradeTime = Double.PositiveInfinity;

        foreach (AudioSource source in singleSfxContainer.GetComponentsInChildren<AudioSource>())
            if (source.clip == policeSfx || source.clip == policeSfxWithVoice)
                source.Stop();

        CarnivalVehicleController car = CarnivalGameManager.Instance != null ? CarnivalGameManager.Instance.GetActiveVehicle() : null;
        if (car != null)
            foreach (AudioSource source in car.GetComponentsInChildren<AudioSource>())
                source.enabled = false;
    }

    void StopAllMusic()
    {
        foreach (AudioSource source in _levelMusic)
            source.Stop();
        if (_ownMusic != null)
            _ownMusic.Stop();
    }

    void UpdateCarSounds()
    {
        CarnivalGameManager game = CarnivalGameManager.Instance;
        if (game == null || (_engine == null && _lowFuel == null))
            return;

        // Not while paused or out of fuel. Not judged by Time.timeScale: smashing a building
        // stops time for a moment, and the sounds should carry on through it.
        bool driving = !CarnivalPauseController.IsPaused && game.CurrentFuelAmount > 0f;

        if (_lowFuel != null)
        {
            bool low = driving && game.CurrentFuelAmount < game.MaxFuelAmount * lowFuelLevel;
            if (low && !_lowFuel.isPlaying)
                _lowFuel.Play();
            else if (!low && _lowFuel.isPlaying)
                _lowFuel.Stop();
        }

        if (_engine == null)
            return;

        CarnivalVehicleController car = game.GetActiveVehicle();
        if (car != _car)
        {
            _car = car;
            // The car's built-in engine noise would play on top
            if (car != null && car.EngineSource != null)
                car.EngineSource.mute = true;
        }

        if (!driving || car == null)
        {
            _engine.volume = 0f;
            return;
        }

        float speed = Mathf.Clamp01(Mathf.Abs(car.GetVelocityRatio()));
        float effort = Mathf.Clamp01(Mathf.Max(car.ThrottleInput, speed));
        _engine.volume = Mathf.MoveTowards(_engine.volume, carAccelerationVolume * Mathf.Lerp(0.15f, 1f, effort), Time.deltaTime * 3f);
        _engine.pitch = Mathf.Lerp(0.8f, 1.8f, speed);
    }

    void AddButtonSounds()
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                if (button.GetComponent<CarnivalButtonSounds>() == null)
                    button.gameObject.AddComponent<CarnivalButtonSounds>();
    }

    public void PlayButtonHover()
    {
        PlayButtonSound(buttonHoverSound, buttonHoverVolume);
    }

    public void PlayButtonClick()
    {
        PlayButtonSound(buttonClickSound, buttonClickVolume);
    }

    void PlayButtonSound(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        if (_buttonSource == null)
        {
            _buttonSource = new GameObject("ButtonSounds").AddComponent<AudioSource>();
            _buttonSource.playOnAwake = false;
            _buttonSource.ignoreListenerPause = true;
            DontDestroyOnLoad(_buttonSource.gameObject);
        }
        _buttonSource.outputAudioMixerGroup = MixerGroup("Sfx");
        _buttonSource.PlayOneShot(clip, volume);
    }


    public void StartMusic(int startLevel = 1)
    {
        currentMusic = startLevel;
        nextEventTime = AudioSettings.dspTime + 2f; //1 seconds for buffer
        currentMusicPart = 'a';
        switch (startLevel)
        {
            case 1 : PlayNext(music_1_start);break;
            case 2 : PlayNext(music_2_loopback);break;
            case 3 : PlayNext(music_3_loopback);break;
            case 4 : PlayNext(music_4_loopback);break;
            case 5 : PlayNext(music_5_main);break;
            default: Debug.LogError("Invalid start music id : needs to be between 1 and 5");break;
        }
    }

    void ChooseNextAudio()
    {
        if(currentMusic == 1){
            if(music_1_loopback.isPlaying || music_1_start.isPlaying){
                PlayNext(music_1_main);
            }else{
                if(requestingCarChange){
                    upgradeTime = nextEventTime + 0.8d;
                    PlayNext(music_2_start);
                    PlayNext(music_2_main_a);
                    currentMusic = 2;
                    currentMusicPart = 'a';
                    requestingCarChange = false;
                    
                }else{
                    PlayNext(music_1_loopback);
                }
            }
        }else if(currentMusic == 2){
            if(music_2_loopback.isPlaying){
                PlayNext(music_2_main_a);
                currentMusicPart = 'a';
            }else{
                if(requestingCarChange){
                    upgradeTime = nextEventTime + 0.75d;
                    if(currentMusicPart == 'a'){
                        PlayNext(music_2_end_a);
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_2_end_b);
                    }else{
                        PlayNext(music_2_end_c);
                    }
                    PlayNext(music_3_start);
                    PlayNext(music_3_main_a);
                    currentMusic = 3;
                    currentMusicPart = 'a';
                    requestingCarChange = false;
                }else{
                    if(currentMusicPart == 'a'){
                        PlayNext(music_2_main_b);
                        currentMusicPart = 'b';
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_2_main_c);
                        currentMusicPart = 'c';
                    }else{
                        PlayNext(music_2_loopback);
                        currentMusicPart = 'a';
                    }
                }
            }
        }else if(currentMusic == 3){
            if(music_3_loopback.isPlaying){
                PlayNext(music_3_main_a);
                currentMusicPart = 'a';
            }else{
                if(requestingCarChange){
                    upgradeTime = nextEventTime + 0.66666666d;
                    if(currentMusicPart == 'a'){
                        PlayNext(music_3_end_a);
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_3_end_b);
                    }else{
                        PlayNext(music_3_end_c);
                    }
                    PlayNext(music_4_start);
                    PlayNext(music_4_main_a);
                    currentMusic = 4;
                    currentMusicPart = 'a';
                    requestingCarChange = false;
                }else{
                    if(currentMusicPart == 'a'){
                        PlayNext(music_3_main_b);
                        currentMusicPart = 'b';
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_3_main_c);
                        currentMusicPart = 'c';
                    }else{
                        PlayNext(music_3_loopback);
                        currentMusicPart = 'a';
                    }
                }
            }
        }else if(currentMusic == 4){
            if(music_4_loopback.isPlaying){
                PlayNext(music_4_main_a);
                currentMusicPart = 'a';
            }else{
                if(requestingCarChange){
                    upgradeTime = nextEventTime + 0.66666666d;
                    if(currentMusicPart == 'a'){
                        PlayNext(music_4_end_a);
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_4_end_b);
                    }else{
                        PlayNext(music_4_end_c);
                    }
                    PlayNext(music_5_main);
                    currentMusic = 5;
                    currentMusicPart = '?';
                    requestingCarChange = false;
                }else{
                    if(currentMusicPart == 'a'){
                        PlayNext(music_4_main_b);
                        currentMusicPart = 'b';
                    }else if(currentMusicPart == 'b'){
                        PlayNext(music_4_main_c);
                        currentMusicPart = 'c';
                    }else{
                        PlayNext(music_4_loopback);
                        currentMusicPart = 'a';
                    }
                }
            }
        }else if(currentMusic != 5){
            if (logMessages)
            {
                Debug.LogError("What the fuck is this music ?");
            }
        }
    }

    void PlayNext(AudioSource src){
        if (logMessages)
        {
            Debug.Log("Playing at " + nextEventTime.ToString() + " next music: " + src.name);
        }

        src.PlayScheduled(nextEventTime);
        nextEventTime += (double)src.clip.samples / src.clip.frequency;
    }

    void TriggerUpgrade(){
        CarnivalGameManager.Instance.LeveledUp();

        if (logMessages)
        {
            Debug.Log("NOW UPGRADE TO LEVEL " + currentMusic.ToString());
        }
    }

    public void RequestCarUpgrade()
    {
        if(requestingCarChange){
            if (logMessages)
            {
                Debug.LogWarning("You've already requested a car upgrade that hasn't happened yet !");
            }
        }else{
            if (logMessages)
            {
                Debug.LogWarning("Car upgrade request registered. Please wait for the music loop to finish");
            }
            requestingCarChange = true;
        }
    }

    public void TryPoliceSfx(){
        if(Time.time - lastPoliceWithVoice > 200f && Time.time - lastPolice > 30f){
            GameObject newSingleSfxPlayer = Instantiate(singleSfxPlayerPrefab, singleSfxContainer.transform);
            newSingleSfxPlayer.GetComponent<AudioSource>().clip = policeSfxWithVoice;
            lastPoliceWithVoice = Time.time;
            lastPolice = Time.time;
        }else if(Time.time - lastPolice > 30f){
            GameObject newSingleSfxPlayer = Instantiate(singleSfxPlayerPrefab, singleSfxContainer.transform);
            newSingleSfxPlayer.GetComponent<AudioSource>().clip = policeSfx;
            lastPolice = Time.time;
        }
    }
    public enum TypeOfSfx
    {
        barril, big_building, bush, car_crash, cone_hit, fence_break, fire_hydrant, fuel, metal_bin, metal_post_big, metal_post_small, small_building, stone_wall_break, tree, ui_click
    }

    public void PlaySingleSfx(Vector3 position, TypeOfSfx sfxType, float pitch = 1f){
        GameObject newSingleSfxPlayer = Instantiate(singleSfxPlayerPrefab, position,Quaternion.identity, singleSfxContainer.transform);

        AudioClip clip= singleSfxs.FirstOrDefault(x => x.name == sfxType.ToString()).clip;

        if (clip != null)
        {
            AudioSource source = newSingleSfxPlayer.GetComponent<AudioSource>();
            source.clip = clip;
            source.pitch = pitch;
        }
        else
        { 
            Debug.LogError("Trying to PlaySingleSfx on a unknown gameobject name: " + sfxType.ToString());
            Destroy(newSingleSfxPlayer);
        }
    }

    public enum PauseMenuVolume
    {
        music, sfx
    }

    public void SetVolume(PauseMenuVolume mixerGroup, float volume){
        //volume is a float in [0,1]
        //default volume is 0.8 for music and 0.65 for sfx
        if(mixerGroup == PauseMenuVolume.music){
            mixer.SetFloat("MusicVolume", volume);
        }else{
            mixer.SetFloat("SfxVolume", volume);
        }
    }
}

using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[System.Serializable]
public class UISound
{
    public string name;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0.1f, 3f)] public float basePitch = 1f;

    [Header("Randomization")]
    public bool randomizePitch = false;
    [Range(0f, 0.5f)] public float pitchVariation = 0.1f;
}

[DefaultExecutionOrder(-10000)]
public class UIAudioManager : MonoBehaviour
{
    public static UIAudioManager Instance { get; private set; }

    [Header("UI Sounds (SFX)")]
    public UISound[] sounds;

    [Header("Automatic UI feedback")]
    public bool automaticButtonSounds = true;
    public string defaultButtonSound = "Click";
    private int lastUiSoundFrame = -1;
    private int suppressedFeedbackFrame = -1;

    public static bool IsComposerUI(Transform source) => source != null &&
        (source.GetComponentInParent<ChatComposerView>(true) != null ||
         source.GetComponentInParent<ChatEmojiKeyboard>(true) != null);

    public static void SuppressAutomaticFeedback()
    {
        if (Instance != null) Instance.suppressedFeedbackFrame = Time.frameCount;
    }
    private bool buttonFeedbackPending;
    private readonly List<RaycastResult> buttonHits = new List<RaycastResult>();
    private readonly Dictionary<int, ButtonPress> buttonPresses = new Dictionary<int, ButtonPress>();
    private EventSystem pointerEventSystem;
    private PointerEventData buttonPointer;

    private sealed class ButtonPress
    {
        public Selectable Control;
        public Vector2 Position;
        public bool Dragged;
    }

    // Observe input before EventSystem dispatches it, then provide a sound only
    // if the button's own handler/panel animation did not already play one.
    private void Update()
    {
        buttonFeedbackPending = false;
        if (!automaticButtonSounds || !isSfxOn || EventSystem.current == null)
        { buttonPresses.Clear(); return; }
        int touchCount = UnityEngine.Input.touchCount;
        if (touchCount > 0)
        {
            for (int i = 0; i < touchCount; i++)
            {
                var touch = UnityEngine.Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began) BeginButtonPress(touch.fingerId, touch.position);
                else if (touch.phase == TouchPhase.Canceled) buttonPresses.Remove(touch.fingerId);
                else TrackButtonPress(touch.fingerId, touch.position, touch.phase == TouchPhase.Ended);
            }
        }
        else
        {
            if (UnityEngine.Input.GetMouseButtonDown(0)) BeginButtonPress(-1, UnityEngine.Input.mousePosition);
            else TrackButtonPress(-1, UnityEngine.Input.mousePosition, UnityEngine.Input.GetMouseButtonUp(0));
        }
        var events = EventSystem.current;
        if (events.sendNavigationEvents && events.currentInputModule is StandaloneInputModule module &&
            UnityEngine.Input.GetButtonDown(module.submitButton))
        {
            var selected = events.currentSelectedGameObject;
            var button = selected != null ? selected.GetComponent<Selectable>() : null;
            if (SupportsFeedback(button) && button.IsActive() && button.IsInteractable()) buttonFeedbackPending = true;
        }
    }

    private void LateUpdate()
    {
        if (!buttonFeedbackPending || lastUiSoundFrame == Time.frameCount || suppressedFeedbackFrame == Time.frameCount) return;
        if (sounds != null && Array.Exists(sounds, sound => sound != null &&
            sound.name == defaultButtonSound && sound.clip != null)) PlaySound(defaultButtonSound);
    }

    private Selectable ControlAt(Vector2 position)
    {
        var events = EventSystem.current;
        if (events == null) return null;
        if (pointerEventSystem != events || buttonPointer == null)
        { pointerEventSystem = events; buttonPointer = new PointerEventData(events); }
        buttonPointer.Reset();
        buttonPointer.position = position;
        buttonHits.Clear();
        events.RaycastAll(buttonPointer, buttonHits);
        foreach (var hit in buttonHits)
        {
            if (hit.gameObject == null) continue;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
            var button = handler != null ? handler.GetComponent<Selectable>() : null;
            // A blocking graphic must not let feedback leak to a button below it.
            return SupportsFeedback(button) && button.IsActive() && button.IsInteractable() ? button : null;
        }
        return null;
    }

    private static bool SupportsFeedback(Selectable control) => control != null && !IsComposerUI(control.transform) &&
        (control is Button || control is Toggle || control is Dropdown || control is TMPro.TMP_Dropdown);

    private void BeginButtonPress(int pointer, Vector2 position)
    {
        var button = ControlAt(position);
        if (button == null) { buttonPresses.Remove(pointer); return; }
        buttonPresses[pointer] = new ButtonPress { Control = button, Position = position };
    }

    private void TrackButtonPress(int pointer, Vector2 position, bool released)
    {
        if (!buttonPresses.TryGetValue(pointer, out var press)) return;
        float threshold = Mathf.Max(1, EventSystem.current.pixelDragThreshold);
        if ((position - press.Position).sqrMagnitude > threshold * threshold) press.Dragged = true;
        if (!released) return;
        buttonPresses.Remove(pointer);
        if (!press.Dragged && press.Control != null && ControlAt(position) == press.Control)
            buttonFeedbackPending = true;
    }

    [Header("Menu Music")]
    public AudioClip menuMusicClip;
    [Range(0f, 1f)] public float musicVolume = 0.5f;

    private AudioSource sfxSource;
    private AudioSource loopingSfxSource;
    private AudioSource musicSource;

    private string requestedLoopSoundName;

    private bool isSfxOn = true;
    private bool isMusicOn = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        loopingSfxSource = gameObject.AddComponent<AudioSource>();
        loopingSfxSource.playOnAwake = false;
        loopingSfxSource.spatialBlend = 0f;
        loopingSfxSource.loop = true;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.loop = true;

        LoadAudioSettings();
        PlayMenuMusic();
    }

    public void LoadAudioSettings()
    {
        isSfxOn = PlayerPrefs.GetInt(PrefsKeys.SfxSetting, 1) == 1;
        isMusicOn = PlayerPrefs.GetInt(PrefsKeys.MusicSetting, 1) == 1;

        UpdateMusicState();
    }

    public void ApplySettings(bool sfxState, bool musicState)
    {
        isSfxOn = sfxState;
        isMusicOn = musicState;

        UpdateMusicState();
        UpdateLoopingSfxState();
    }

    private void UpdateMusicState()
    {
        if (isMusicOn)
        {
            if (!musicSource.isPlaying && musicSource.clip != null)
            {
                musicSource.Play();
            }
            musicSource.volume = musicVolume;
        }
        else
        {
            musicSource.Pause();
        }
    }

    public void PlayMenuMusic()
    {
        if (menuMusicClip != null)
        {
            musicSource.clip = menuMusicClip;
            if (isMusicOn)
            {
                musicSource.Play();
            }
        }
    }

    public void PlaySound(string soundName)
    {
        if (!isSfxOn || sounds == null) return;

        UISound s = Array.Find(sounds, sound => sound != null && sound.name == soundName);

        if (s != null && sfxSource != null)
        {
            if (s.clip == null) return;
            lastUiSoundFrame = Time.frameCount;
            float finalPitch = s.basePitch;
            if (s.randomizePitch)
            {
                finalPitch += UnityEngine.Random.Range(-s.pitchVariation, s.pitchVariation);
            }

            sfxSource.pitch = finalPitch;
            sfxSource.PlayOneShot(s.clip, s.volume);
        }
        else if (s == null)
        {
            GameLog.LogWarning($"[UIAudio] Sound '{soundName}' not found!");
        }
    }

    public void PlayLoopingSound(string soundName)
    {
        if (string.IsNullOrEmpty(soundName)) return;

        requestedLoopSoundName = soundName;
        UpdateLoopingSfxState();
    }

    public void StopLoopingSound(string soundName = null)
    {
        if (!string.IsNullOrEmpty(soundName) &&
            !string.Equals(requestedLoopSoundName, soundName, StringComparison.Ordinal))
        {
            return;
        }

        requestedLoopSoundName = null;

        if (loopingSfxSource == null) return;

        loopingSfxSource.Stop();
        loopingSfxSource.clip = null;
    }

    private void UpdateLoopingSfxState()
    {
        if (loopingSfxSource == null) return;

        if (!isSfxOn || string.IsNullOrEmpty(requestedLoopSoundName))
        {
            loopingSfxSource.Stop();
            loopingSfxSource.clip = null;
            return;
        }

        UISound sound = Array.Find(
            sounds,
            candidate => candidate.name == requestedLoopSoundName);

        if (sound == null || sound.clip == null)
        {
            GameLog.LogWarning($"[UIAudio] Looping sound '{requestedLoopSoundName}' not found!");
            loopingSfxSource.Stop();
            loopingSfxSource.clip = null;
            return;
        }

        if (loopingSfxSource.isPlaying && loopingSfxSource.clip == sound.clip)
        {
            loopingSfxSource.volume = sound.volume;
            return;
        }

        float finalPitch = sound.basePitch;
        if (sound.randomizePitch)
        {
            finalPitch += UnityEngine.Random.Range(-sound.pitchVariation, sound.pitchVariation);
        }

        loopingSfxSource.Stop();
        loopingSfxSource.clip = sound.clip;
        loopingSfxSource.volume = sound.volume;
        loopingSfxSource.pitch = finalPitch;
        loopingSfxSource.Play();
    }
}

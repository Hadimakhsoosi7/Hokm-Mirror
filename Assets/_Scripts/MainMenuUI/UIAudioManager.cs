using UnityEngine;
using System;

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

public class UIAudioManager : MonoBehaviour
{
    public static UIAudioManager Instance { get; private set; }

    [Header("UI Sounds (SFX)")]
    public UISound[] sounds;

    [Header("Menu Music")]
    public AudioClip menuMusicClip;
    [Range(0f, 1f)] public float musicVolume = 0.5f;

    private AudioSource sfxSource;
    private AudioSource musicSource;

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

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.loop = true;

        LoadAudioSettings();
        PlayMenuMusic();
    }

    public void LoadAudioSettings()
    {
        isSfxOn = PlayerPrefs.GetInt("SFXSetting", 1) == 1;
        isMusicOn = PlayerPrefs.GetInt("MusicSetting", 1) == 1;

        UpdateMusicState();
    }

    public void ApplySettings(bool sfxState, bool musicState)
    {
        isSfxOn = sfxState;
        isMusicOn = musicState;

        UpdateMusicState();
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
        if (!isSfxOn) return;

        UISound s = Array.Find(sounds, sound => sound.name == soundName);

        if (s != null && sfxSource != null)
        {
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
            Debug.LogWarning($"[UIAudio] Sound '{soundName}' not found!");
        }
    }
}
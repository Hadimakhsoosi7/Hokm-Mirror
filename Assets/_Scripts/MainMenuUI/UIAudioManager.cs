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

    [Header("UI Sounds")]
    public UISound[] sounds;

    private AudioSource audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    public void PlaySound(string soundName)
    {
        UISound s = Array.Find(sounds, sound => sound.name == soundName);

        if (s != null && audioSource != null)
        {
            float finalPitch = s.basePitch;
            if (s.randomizePitch)
            {
                finalPitch += UnityEngine.Random.Range(-s.pitchVariation, s.pitchVariation);
            }

            audioSource.pitch = finalPitch;
            audioSource.PlayOneShot(s.clip, s.volume);
        }
        else if (s == null)
        {
            Debug.LogWarning($"[UIAudio] Sound '{soundName}' not found!");
        }
    }
}
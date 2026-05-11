using UnityEngine;

public class HokmAudioManager : MonoBehaviour
{
    public static HokmAudioManager Instance { get; private set; }

    [Header("Audio Clips")]
    [SerializeField] private AudioClip cardDealSound;
    [SerializeField] private AudioClip cardPlaySound;
    [SerializeField] private AudioClip cardCutSound;
    [SerializeField] private AudioClip trumpSelectedSound;
    [SerializeField] private AudioClip roundStartSound;
    [SerializeField] private AudioClip roundEndSound;
    [SerializeField] private AudioClip winSound;
    [SerializeField] private AudioClip loseSound;

    private AudioSource audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            Debug.LogWarning("[Audio] No AudioSource found, adding one...");
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.volume = 1f;
        audioSource.spatialBlend = 0f;

        Debug.Log($"[Audio] Initialized. AudioSource: {audioSource != null}");
    }

    // 👇 تغییرات در این بخش اعمال شده است 👇
    public void PlayCardDeal()
    {
        // تولید یک عدد تصادفی بین 0.7 و 1.0
        float randomPitch = Random.Range(0.95f, 1f);
        PlaySound(cardDealSound, randomPitch);
    }

    public void PlayCardPlay() => PlaySound(cardPlaySound);
    public void PlayCardCut() => PlaySound(cardCutSound);
    public void PlayTrumpSelected() => PlaySound(trumpSelectedSound);
    public void PlayRoundStart() => PlaySound(roundStartSound);
    public void PlayRoundEnd() => PlaySound(roundEndSound);
    public void PlayWin() => PlaySound(winSound);
    public void PlayLose() => PlaySound(loseSound);

    // پارامتر pitch اضافه شد و مقدار پیش‌فرض آن 1 قرار داده شد
    private void PlaySound(AudioClip clip, float pitch = 1f)
    {
        if (clip != null && audioSource != null)
        {
            // تنظیم Pitch قبل از پخش صدا
            audioSource.pitch = pitch;

            Debug.Log($"[Audio] Playing: {clip.name} | Pitch: {pitch} | Enabled: {audioSource.enabled}");
            audioSource.PlayOneShot(clip, 1f);
        }
    }
}
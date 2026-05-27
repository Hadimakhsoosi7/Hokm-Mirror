using UnityEngine;

public class HokmAudioManager : MonoBehaviour
{
    public static HokmAudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource musicSource;

    [Header("Music")]
    [SerializeField] private AudioClip gameplayBGM;

    [Header("Audio Clips (SFX)")]
    [SerializeField] private AudioClip cardDealSound;
    [SerializeField] private AudioClip cardPlaySound;
    [SerializeField] private AudioClip cardCut1Sound; // برش اول
    [SerializeField] private AudioClip cardCut2Sound; // رو دست بریدن (دوم)
    [SerializeField] private AudioClip cardCut3Sound; // رو دست بریدن (سوم)
    [SerializeField] private AudioClip trickEndSound;
    [SerializeField] private AudioClip trumpSelectedSound;
    [SerializeField] private AudioClip roundStartSound;
    [SerializeField] private AudioClip roundEndSound;
    [SerializeField] private AudioClip winSound;
    [SerializeField] private AudioClip loseSound;

    // متغیرهایی برای ذخیره وضعیت فعلی صدا
    public bool IsMusicMuted { get; private set; } = false;
    public bool IsSFXMuted { get; private set; } = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // ساخت AudioSource ها به صورت خودکار اگر در ادیتور اختصاص داده نشده باشند
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();

        sfxSource.playOnAwake = false;

        musicSource.loop = true;
        musicSource.playOnAwake = false;
    }

    private void Start()
    {
        // پخش موسیقی پس‌زمینه در شروع بازی
        PlayBGM();
    }

    private void PlayBGM()
    {
        if (gameplayBGM != null && musicSource != null)
        {
            musicSource.clip = gameplayBGM;
            musicSource.Play();
        }
    }

    // --- توابع کنترل از طریق دکمه‌های UI ---

    public void ToggleMusic()
    {
        IsMusicMuted = !IsMusicMuted;
        if (musicSource != null)
        {
            musicSource.mute = IsMusicMuted;
        }
    }

    public void ToggleSFX()
    {
        IsSFXMuted = !IsSFXMuted;
        if (sfxSource != null)
        {
            sfxSource.mute = IsSFXMuted;
        }
    }

    // --- توابع پخش افکت‌های صوتی ---

    public void PlayCardDeal() => PlaySound(cardDealSound);
    public void PlayCardPlay() => PlaySound(cardPlaySound);
    public void PlayCardCut(int cutLevel)
    {
        if (cutLevel == 1) PlaySound(cardCut1Sound);
        else if (cutLevel == 2) PlaySound(cardCut2Sound);
        else if (cutLevel >= 3) PlaySound(cardCut3Sound);
    }
    public void PlayTrickEnd() => PlaySound(trickEndSound);
    public void PlayTrumpSelected() => PlaySound(trumpSelectedSound);
    public void PlayRoundStart() => PlaySound(roundStartSound);
    public void PlayRoundEnd() => PlaySound(roundEndSound);
    public void PlayWin() => PlaySound(winSound);
    public void PlayLose() => PlaySound(loseSound);

    private void PlaySound(AudioClip clip)
    {
        // فقط در صورتی پخش کن که SFX قطع نباشد
        if (clip != null && sfxSource != null && !IsSFXMuted)
        {
            sfxSource.PlayOneShot(clip, 1f);
        }
    }
}
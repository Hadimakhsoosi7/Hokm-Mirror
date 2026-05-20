using UnityEngine;

public class HokmAudioManager : MonoBehaviour
{
    public static HokmAudioManager Instance { get; private set; }

    [Header("Audio Clips")]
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
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.volume = 1f;
        audioSource.spatialBlend = 0f;
    }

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
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip, 1f);
        }
    }
}
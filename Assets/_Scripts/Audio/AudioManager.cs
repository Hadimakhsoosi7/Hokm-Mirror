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
        audioSource = gameObject.AddComponent<AudioSource>();
    }

    public void PlayCardDeal() => PlaySound(cardDealSound);
    public void PlayCardPlay() => PlaySound(cardPlaySound);
    public void PlayCardCut() => PlaySound(cardCutSound);
    public void PlayTrumpSelected() => PlaySound(trumpSelectedSound);
    public void PlayRoundStart() => PlaySound(roundStartSound);
    public void PlayRoundEnd() => PlaySound(roundEndSound);
    public void PlayWin() => PlaySound(winSound);
    public void PlayLose() => PlaySound(loseSound);

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip);
    }
}

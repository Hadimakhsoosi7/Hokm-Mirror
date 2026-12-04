using System.Collections;
using UnityEngine;

public class ChestAnimationController : MonoBehaviour
{
    private const float ReadTime = .35f;

    public event System.Action<int> RewardRevealed;
    public event System.Action SequenceFinished;
    public event System.Action SummaryStarted;
    public bool IsPlaying => sequenceIsPlaying;
    public bool CanAcceptInput => !skipRequested && Time.unscaledTime >= nextInputTime;

    public void ConfigureRewards(int count)
    {
        maxCardCollectionClicks = Mathf.Max(1, count);
        if (chestAnimator) chestAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        if (cardsAnimator) cardsAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        ResetChest();
        if (chestAnimator) chestAnimator.Rebind();
        if (cardsAnimator) cardsAnimator.Rebind();
    }
    [Header("Animators")]
    [SerializeField] private Animator chestAnimator;
    [SerializeField] private Animator cardsAnimator;

    [Header("Animation Clips")]
    [SerializeField] private AnimationClip chestOpeningAnimation;
    [SerializeField] private AnimationClip chestThrowAnimation;
    [SerializeField] private AnimationClip cardThrowAnimation;
    [SerializeField] private AnimationClip chestFinishAnimation;
    [SerializeField] private AnimationClip cardFinishAnimation;

    [Header("Sound Effects")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip chestOpeningSFX;
    [SerializeField] private AudioClip chestThrowSFX;

    [Range(0f, 1f)]
    [SerializeField] private float openingSFXVolume = 1f;

    [Range(0f, 1f)]
    [SerializeField] private float throwSFXVolume = 1f;

    [Header("Sparkles Audio")]
    [Tooltip("Looping sparkle audio that plays before the chest opens.")]
    [SerializeField] private AudioSource sparklesAudioSource;

    [Header("Click Settings")]
    [Tooltip("Total number of times the card reward can be collected.")]
    [Min(1)]
    [SerializeField] private int maxCardCollectionClicks = 4;

    [Header("Throw Timing")]
    [Tooltip(
        "Card throw timing relative to the chest throw.\n" +
        "0 = same time\n" +
        "Positive = card plays later\n" +
        "Negative = card plays earlier")]
    [SerializeField] private float cardThrowTimeOffset = 0f;

    [Header("Finish Timing")]
    [Tooltip(
        "Card finish timing relative to the chest finish.\n" +
        "0 = same time\n" +
        "Positive = card plays later\n" +
        "Negative = card plays earlier")]
    [SerializeField] private float cardFinishTimeOffset = 0f;

    private int collectionClickCount;
    private bool sequenceIsPlaying;
    private bool finishSequencePlayed;
    private bool opened;
    private bool skipRequested;
    private float nextInputTime;

    private void Start()
    {
        StartSparklesAudio();
    }

    public void OnChestButtonPressed()
    {
        if (!CanAcceptInput) return;
        if (sequenceIsPlaying)
        {
            skipRequested = true;
            return;
        }
        if (finishSequencePlayed) return;

        if (!opened) StartCoroutine(OpenSequence());
        else if (collectionClickCount < maxCardCollectionClicks) StartCoroutine(ThrowSequence());
        else StartCoroutine(FinishSequence());
    }

    private IEnumerator OpenSequence()
    {
        sequenceIsPlaying = true;
        StopSparklesAudio();
        PlayAnimation(chestAnimator, chestOpeningAnimation);
        PlaySFX(chestOpeningSFX, openingSFXVolume);

        float endsAt = Time.unscaledTime + GetClipDuration(chestOpeningAnimation, chestAnimator);
        while (!skipRequested && Time.unscaledTime < endsAt)
            yield return null;
        if (skipRequested) CompleteAnimation(chestAnimator, chestOpeningAnimation);

        opened = true;
        EndStep();
    }

    private IEnumerator ThrowSequence()
    {
        sequenceIsPlaying = true;
        int rewardIndex = collectionClickCount++;
        yield return PlayPairedAnimations(chestThrowAnimation, cardThrowAnimation, cardThrowTimeOffset,
            () => RewardRevealed?.Invoke(rewardIndex), chestThrowSFX);
        EndStep();
    }

    private IEnumerator FinishSequence()
    {
        sequenceIsPlaying = true;
        finishSequencePlayed = true;
        yield return PlayPairedAnimations(chestFinishAnimation, cardFinishAnimation, cardFinishTimeOffset,
            () => SummaryStarted?.Invoke());
        EndStep();
        SequenceFinished?.Invoke();
    }

    private IEnumerator PlayPairedAnimations(AnimationClip chestClip, AnimationClip cardClip, float offset,
        System.Action showCards, AudioClip chestSound = null)
    {
        CalculateRelativeStartTimes(offset, out float chestDelay, out float cardDelay);
        float startedAt = Time.unscaledTime;
        float chestEndsAt = 0f, cardsEndAt = 0f;
        bool chestStarted = false, cardStarted = false;
        while (!skipRequested)
        {
            float now = Time.unscaledTime;
            if (!chestStarted && now - startedAt >= chestDelay)
            {
                chestStarted = true;
                PlayAnimation(chestAnimator, chestClip);
                PlaySFX(chestSound, throwSFXVolume);
                chestEndsAt = now + GetClipDuration(chestClip, chestAnimator);
            }
            if (!cardStarted && now - startedAt >= cardDelay)
            {
                cardStarted = true;
                showCards();
                PlayAnimation(cardsAnimator, cardClip);
                cardsEndAt = now + GetClipDuration(cardClip, cardsAnimator);
            }
            if (chestStarted && cardStarted && now >= Mathf.Max(chestEndsAt, cardsEndAt))
                yield break;
            yield return null;
        }

        if (!cardStarted) showCards();
        CompleteAnimation(chestAnimator, chestClip);
        CompleteAnimation(cardsAnimator, cardClip);
    }

    private void EndStep()
    {
        sequenceIsPlaying = false;
        skipRequested = false;
        nextInputTime = Time.unscaledTime + ReadTime;
    }

    private static void CompleteAnimation(Animator target, AnimationClip clip)
    {
        if (!target || !clip) return;
        target.Play(clip.name, 0, 1f);
        target.Update(0f);
    }

    private static void CalculateRelativeStartTimes(
        float cardTimeOffset,
        out float chestStartTime,
        out float cardStartTime)
    {
        if (cardTimeOffset >= 0f)
        {
            // Chest starts first, card starts later.
            chestStartTime = 0f;
            cardStartTime = cardTimeOffset;
        }
        else
        {
            // Card starts first, chest starts later.
            cardStartTime = 0f;
            chestStartTime = Mathf.Abs(cardTimeOffset);
        }
    }

    private void StartSparklesAudio()
    {
        if (sparklesAudioSource == null || !gameObject.activeInHierarchy)
            return;

        sparklesAudioSource.enabled = true;
        sparklesAudioSource.loop = true;

        if (!sparklesAudioSource.isPlaying)
            sparklesAudioSource.Play();
    }

    private void StopSparklesAudio()
    {
        if (sparklesAudioSource == null)
            return;

        sparklesAudioSource.Stop();
        sparklesAudioSource.enabled = false;
    }

    private void PlaySFX(AudioClip audioClip, float volume)
    {
        if (audioSource == null || audioClip == null)
            return;

        audioSource.PlayOneShot(audioClip, volume);
    }

    private static void PlayAnimation(
        Animator targetAnimator,
        AnimationClip animationClip)
    {
        if (targetAnimator == null || animationClip == null)
            return;

        // The Animator state must have the same name as the clip.
        targetAnimator.Play(animationClip.name, 0, 0f);
    }

    private static float GetClipDuration(
        AnimationClip animationClip,
        Animator targetAnimator)
    {
        if (animationClip == null)
            return 0f;

        float animatorSpeed = targetAnimator != null
            ? Mathf.Abs(targetAnimator.speed)
            : 1f;

        if (animatorSpeed <= 0f)
            animatorSpeed = 1f;

        return animationClip.length / animatorSpeed;
    }

    // Call this method if you want to reset the chest.
    public void ResetChest()
    {
        StopAllCoroutines();

        collectionClickCount = 0;
        sequenceIsPlaying = false;
        finishSequencePlayed = false;
        opened = false;
        skipRequested = false;
        nextInputTime = 0f;

        StartSparklesAudio();
    }
}

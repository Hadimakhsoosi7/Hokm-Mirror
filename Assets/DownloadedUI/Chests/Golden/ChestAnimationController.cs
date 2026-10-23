using System.Collections;
using UnityEngine;

public class ChestAnimationController : MonoBehaviour
{
    public event System.Action<int> RewardRevealed;
    public event System.Action SequenceFinished;
    public event System.Action SummaryStarted;
    public bool IsPlaying => sequenceIsPlaying;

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

    private void Start()
    {
        StartSparklesAudio();
    }

    // Assign this method to the button's OnClick event.
    public void OnChestButtonPressed()
    {
        if (sequenceIsPlaying || finishSequencePlayed)
            return;

        // After all card collections, the next click
        // plays the finish animations.
        if (collectionClickCount >= maxCardCollectionClicks)
        {
            StartCoroutine(FinishSequence());
            return;
        }

        collectionClickCount++;

        if (collectionClickCount == 1)
            StartCoroutine(OpenAndThrowSequence());
        else
            StartCoroutine(ThrowSequence());
    }

    private IEnumerator OpenAndThrowSequence()
    {
        sequenceIsPlaying = true;

        // Stop and disable the sparkle sound on the exact
        // frame that the chest opening animation begins.
        StopSparklesAudio();

        PlayAnimation(chestAnimator, chestOpeningAnimation);
        PlaySFX(chestOpeningSFX, openingSFXVolume);

        float openingDuration = GetClipDuration(
            chestOpeningAnimation,
            chestAnimator
        );

        // Chest throw begins when opening finishes.
        float chestStartTime = openingDuration;

        // Negative offset lets the card start before the chest throw.
        float cardStartTime = Mathf.Max(
            0f,
            openingDuration + cardThrowTimeOffset
        );

        yield return PlayThrowAnimations(
            chestStartTime,
            cardStartTime
        );

        sequenceIsPlaying = false;
    }

    private IEnumerator ThrowSequence()
    {
        sequenceIsPlaying = true;

        CalculateRelativeStartTimes(
            cardThrowTimeOffset,
            out float chestStartTime,
            out float cardStartTime
        );

        yield return PlayThrowAnimations(
            chestStartTime,
            cardStartTime
        );

        sequenceIsPlaying = false;
    }

    private IEnumerator PlayThrowAnimations(
        float chestStartTime,
        float cardStartTime)
    {
        bool chestStarted = false;
        bool cardStarted = false;
        float elapsedTime = 0f;

        while (!chestStarted || !cardStarted)
        {
            if (!chestStarted && elapsedTime >= chestStartTime)
            {
                PlayAnimation(chestAnimator, chestThrowAnimation);
                PlaySFX(chestThrowSFX, throwSFXVolume);

                chestStarted = true;
            }

            if (!cardStarted && elapsedTime >= cardStartTime)
            {
                RewardRevealed?.Invoke(collectionClickCount - 1);
                PlayAnimation(cardsAnimator, cardThrowAnimation);
                cardStarted = true;
            }

            elapsedTime += Time.unscaledDeltaTime;
            yield return null;
        }

        float chestEndTime =
            chestStartTime +
            GetClipDuration(chestThrowAnimation, chestAnimator);

        float cardEndTime =
            cardStartTime +
            GetClipDuration(cardThrowAnimation, cardsAnimator);

        float remainingTime =
            Mathf.Max(chestEndTime, cardEndTime) - elapsedTime;

        if (remainingTime > 0f)
            yield return new WaitForSecondsRealtime(remainingTime);
    }

    private IEnumerator FinishSequence()
    {
        sequenceIsPlaying = true;
        finishSequencePlayed = true;

        CalculateRelativeStartTimes(
            cardFinishTimeOffset,
            out float chestStartTime,
            out float cardStartTime
        );

        bool chestStarted = false;
        bool cardStarted = false;
        float elapsedTime = 0f;

        while (!chestStarted || !cardStarted)
        {
            if (!chestStarted && elapsedTime >= chestStartTime)
            {
                PlayAnimation(chestAnimator, chestFinishAnimation);
                chestStarted = true;
            }

            if (!cardStarted && elapsedTime >= cardStartTime)
            {
                SummaryStarted?.Invoke();
                PlayAnimation(cardsAnimator, cardFinishAnimation);
                cardStarted = true;
            }

            elapsedTime += Time.unscaledDeltaTime;
            yield return null;
        }

        float chestEndTime =
            chestStartTime +
            GetClipDuration(chestFinishAnimation, chestAnimator);

        float cardEndTime =
            cardStartTime +
            GetClipDuration(cardFinishAnimation, cardsAnimator);

        float remainingTime =
            Mathf.Max(chestEndTime, cardEndTime) - elapsedTime;

        if (remainingTime > 0f)
            yield return new WaitForSecondsRealtime(remainingTime);

        sequenceIsPlaying = false;
        SequenceFinished?.Invoke();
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

        StartSparklesAudio();
    }
}

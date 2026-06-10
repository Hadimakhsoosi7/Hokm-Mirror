using System.Collections;
using UnityEngine;

public class UIElementPromoter : MonoBehaviour
{
    [Header("First-Time Delay")]
    [Tooltip("How long to wait when the menu first opens before showing the element.")]
    public float initialDelay = 2f;

    [Header("Loop Timing Settings (In Seconds)")]
    [Tooltip("How long the element stays completely hidden between cycles.")]
    public float hiddenDuration = 5f;

    [Tooltip("How long the transition takes for scaling up and scaling down.")]
    public float transitionDuration = 0.3f;

    [Header("On-Screen Sequence Settings")]
    [Tooltip("How many times it will alternate (Ring -> Static) before it finally disappears.")]
    public int sequenceLoops = 2;

    [Tooltip("How long it actively rings during ONE burst.")]
    public float ringingDuration = 2f;

    [Tooltip("How long it stays completely still after ONE burst of ringing.")]
    public float staticDuration = 1.5f;

    [Header("Ringing / Wobble Details")]
    [Tooltip("How fast the element rings/shakes.")]
    public float ringSpeed = 20f;

    [Tooltip("How far the element rotates left and right while ringing.")]
    public float ringAngle = 8f;

    [Header("Animation Curves")]
    [Tooltip("Curve from 0 to 1 for showing up.")]
    public AnimationCurve appearanceCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Tooltip("Curve from 1 to 0 for disappearing.")]
    public AnimationCurve disappearanceCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);

    // Internal layout variables
    private Vector3 originalScale;
    private Quaternion originalRotation;
    private bool isRinging = false;
    private Coroutine lifecycleCoroutine;

    // Optimization: Cache Wait instructions to prevent garbage collection spikes on mobile
    private WaitForSeconds cachedInitialDelay;
    private WaitForSeconds cachedHiddenDuration;
    private WaitForSeconds cachedRingingDuration;
    private WaitForSeconds cachedStaticDuration;

    private void Awake()
    {
        originalScale = transform.localScale;
        originalRotation = transform.localRotation;

        // Initialize the visible state to completely hidden
        transform.localScale = Vector3.zero;

        // Pre-allocate the wait timers for peak performance
        cachedInitialDelay = new WaitForSeconds(initialDelay);
        cachedHiddenDuration = new WaitForSeconds(hiddenDuration);
        cachedRingingDuration = new WaitForSeconds(ringingDuration);
        cachedStaticDuration = new WaitForSeconds(staticDuration);
    }

    private void OnEnable()
    {
        transform.localScale = Vector3.zero;
        transform.localRotation = originalRotation;
        isRinging = false;

        lifecycleCoroutine = StartCoroutine(ElementLifecycleRoutine());
    }

    private void OnDisable()
    {
        if (lifecycleCoroutine != null)
        {
            StopCoroutine(lifecycleCoroutine);
        }
        transform.localScale = Vector3.zero;
        transform.localRotation = originalRotation;
        isRinging = false;
    }

    // Main sequence logic flow
    private IEnumerator ElementLifecycleRoutine()
    {
        // 1. Wait out the initial delay first
        yield return cachedInitialDelay;

        while (true)
        {
            // 2. Separate clean method for appearing
            yield return StartCoroutine(AppearScaleRoutine());

            // 3. Run the Ring -> Static sequence bursts
            for (int i = 0; i < sequenceLoops; i++)
            {
                isRinging = true;
                yield return cachedRingingDuration;

                isRinging = false;
                transform.localRotation = originalRotation; // Snaps exactly back to center
                yield return cachedStaticDuration;
            }

            // 4. Separate dedicated method for disappearing safely
            yield return StartCoroutine(DisappearScaleRoutine());

            // 5. Wait Hidden before repeating the entire sequence loop
            yield return cachedHiddenDuration;
        }
    }

    // Dedicated Method: Handles ONLY appearing scale metrics smoothly
    private IEnumerator AppearScaleRoutine()
    {
        float timer = 0f;
        while (timer < transitionDuration)
        {
            timer += Time.deltaTime;
            float percentage = timer / transitionDuration;
            float curveValue = appearanceCurve.Evaluate(percentage);

            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, originalScale, curveValue);
            yield return null;
        }
        transform.localScale = originalScale;
    }

    // Dedicated Method: Safely handles disappearing and forces scale to zero at the end
    private IEnumerator DisappearScaleRoutine()
    {
        float timer = 0f;
        Vector3 currentScaleAtStartOfDisappear = transform.localScale;

        while (timer < transitionDuration)
        {
            timer += Time.deltaTime;
            float percentage = timer / transitionDuration;
            float curveValue = disappearanceCurve.Evaluate(percentage);

            // Evaluates from its current state down to absolute zero
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, currentScaleAtStartOfDisappear, curveValue);
            yield return null;
        }

        // Safety lock: Forces the object to absolute zero layout dimensions
        transform.localScale = Vector3.zero;
    }

    // Handles continuous ringing animation via rotation updates
    private void Update()
    {
        if (isRinging)
        {
            float angle = Mathf.Sin(Time.time * ringSpeed) * ringAngle;
            transform.localRotation = originalRotation * Quaternion.Euler(0, 0, angle);
        }
    }
}
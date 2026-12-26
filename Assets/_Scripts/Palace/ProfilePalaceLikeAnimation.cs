using UnityEngine;

/// <summary>Local heart pop and a short burst using the gameplay win confetti.</summary>
public sealed class ProfilePalaceLikeAnimation : MonoBehaviour
{
    [SerializeField] private RectTransform heart;
    [SerializeField] private WinConfetti confetti;
    [SerializeField, Min(0.1f)] private float heartDuration = 0.55f;
    [SerializeField, Min(0.1f)] private float effectDuration = 2f;
    [SerializeField] private AnimationCurve heartScale = new AnimationCurve(
        new Keyframe(0f, 0.9f), new Keyframe(0.28f, 1.24f),
        new Keyframe(0.62f, 0.96f), new Keyframe(1f, 1f));

    private Vector3 restScale;
    private Quaternion restRotation;
    private float elapsed;
    private bool captured, playing;

    public void Play()
    {
        Capture();
        Stop();
        elapsed = 0f;
        playing = true;
        if (confetti) confetti.Play();
        ApplyHeart(0f);
    }

    public void Stop()
    {
        playing = false;
        if (heart && captured)
        {
            heart.localScale = restScale;
            heart.localRotation = restRotation;
        }
        if (confetti) confetti.Stop();
    }

    private void Capture()
    {
        if (captured || !heart) return;
        restScale = heart.localScale;
        restRotation = heart.localRotation;
        captured = true;
    }

    private void Update() => Advance(Time.unscaledDeltaTime);

    private void Advance(float deltaTime)
    {
        if (!playing) return;
        elapsed += deltaTime;
        ApplyHeart(Mathf.Clamp01(elapsed / Mathf.Max(0.1f, heartDuration)));
        if (elapsed >= Mathf.Max(heartDuration, effectDuration)) Stop();
    }

    private void ApplyHeart(float t)
    {
        if (!heart || !captured) return;
        float scale = heartScale != null ? heartScale.Evaluate(t) : 1f;
        heart.localScale = restScale * scale;
        float tilt = Mathf.Sin(t * Mathf.PI * 2f) * 5f * (1f - t);
        heart.localRotation = restRotation * Quaternion.Euler(0f, 0f, tilt);
    }

    private void OnDisable() => Stop();
}

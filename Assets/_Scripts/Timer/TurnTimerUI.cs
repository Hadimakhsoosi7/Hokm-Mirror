using UnityEngine;
using UnityEngine.UI;

public class TurnTimerUI : MonoBehaviour
{
    [SerializeField] private Image[] playerFillImages;

    [Header("Presentation Smoothing")]
    [SerializeField, Min(1f)] private float fillSmoothingSpeed = 18f;
    [SerializeField, Range(0.05f, 1f)] private float catchUpSnapThreshold = 0.2f;

    private TurnTimerManager _mgr;
    private float _totalDuration;
    private float _startRealtime;
    private bool _isRunning;
    private bool _subscribed;
    private int _currentPlayerIndex = -1;
    private bool _hasVisualSample;

    void OnEnable()
    {
        _isRunning = false;
        _hasVisualSample = false;
        HideAll();
        TrySubscribe();
    }

    void OnDisable()
    {
        _isRunning = false;
        _hasVisualSample = false;
        Unsubscribe();
    }

    void Update()
    {
        if (!_subscribed || _mgr == null)
        {
            _mgr = null;
            _subscribed = false;
            TrySubscribe();
            return;
        }

        if (!_isRunning && _mgr.IsRunning)
        {
            _totalDuration = _mgr.TotalDuration;
            _startRealtime = Time.realtimeSinceStartup - (_totalDuration - _mgr.Remaining);
            _isRunning = true;
        }

        if (_isRunning)
        {
            float elapsed = Time.realtimeSinceStartup - _startRealtime;
            float remaining = Mathf.Max(0f, _totalDuration - elapsed);

            if (_currentPlayerIndex >= 0 && _currentPlayerIndex < 4)
                UpdateSmoothedDisplay(_currentPlayerIndex, remaining);

            if (remaining <= 0f)
            {
                _isRunning = false;
                HideAll();
            }
        }
    }

    public void SetCurrentPlayer(int playerIndex)
    {
        HideAll();

        _currentPlayerIndex = playerIndex;

        if (playerFillImages != null && playerIndex >= 0 && playerIndex < playerFillImages.Length && playerFillImages[playerIndex] != null)
        {
            playerFillImages[playerIndex].gameObject.SetActive(true);
            playerFillImages[playerIndex].fillAmount = GetAuthoritativeRatio();
            _hasVisualSample = true;
        }

        if (_mgr != null && _mgr.IsRunning)
        {
            _totalDuration = _mgr.TotalDuration;
            _startRealtime = Time.realtimeSinceStartup - (_totalDuration - _mgr.Remaining);
            _isRunning = true;
        }
    }

    private void TrySubscribe()
    {
        if (_subscribed) return;
        _mgr = TurnTimerManager.I;
        if (_mgr == null) return;

        _mgr.OnTimerStarted += OnStarted;
        _mgr.OnTimerStopped += OnStopped;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _mgr == null) return;
        _mgr.OnTimerStarted -= OnStarted;
        _mgr.OnTimerStopped -= OnStopped;
        _mgr = null;
        _subscribed = false;
    }

    private void OnStarted(TimerType type, float duration)
    {
        _totalDuration = duration;
        _startRealtime = Time.realtimeSinceStartup;
        _isRunning = true;
        _hasVisualSample = false;

        if (_currentPlayerIndex >= 0 && _currentPlayerIndex < 4)
            UpdateDisplayImmediate(_currentPlayerIndex, duration);
    }

    private void OnStopped()
    {
        _isRunning = false;
        _hasVisualSample = false;
        HideAll();
    }

    private void HideAll()
    {
        if (playerFillImages == null) return;
        for (int i = 0; i < playerFillImages.Length; i++)
        {
            if (playerFillImages[i] != null)
                playerFillImages[i].gameObject.SetActive(false);
        }
    }

    private float GetAuthoritativeRatio()
    {
        if (_mgr == null || !_mgr.IsRunning || _mgr.TotalDuration <= 0f)
            return 1f;

        return Mathf.Clamp01(_mgr.Remaining / _mgr.TotalDuration);
    }

    private void UpdateDisplayImmediate(int playerIndex, float remaining)
    {
        if (playerFillImages == null || playerIndex < 0 || playerIndex >= playerFillImages.Length) return;
        if (playerFillImages[playerIndex] == null) return;
        if (_totalDuration <= 0f) return;

        playerFillImages[playerIndex].fillAmount = Mathf.Clamp01(remaining / _totalDuration);
        _hasVisualSample = true;
    }

    private void UpdateSmoothedDisplay(int playerIndex, float remaining)
    {
        if (playerFillImages == null || playerIndex < 0 || playerIndex >= playerFillImages.Length) return;

        Image fillImage = playerFillImages[playerIndex];
        if (fillImage == null || _totalDuration <= 0f) return;

        float targetRatio = Mathf.Clamp01(remaining / _totalDuration);
        float difference = Mathf.Abs(fillImage.fillAmount - targetRatio);

        // Catch-up can legitimately jump the authoritative clock. Large
        // corrections must be exact immediately; ordinary 20 ms simulation
        // steps are interpolated only in the presentation layer.
        if (!_hasVisualSample || difference >= catchUpSnapThreshold)
        {
            fillImage.fillAmount = targetRatio;
            _hasVisualSample = true;
            return;
        }

        float blend = 1f - Mathf.Exp(-Mathf.Max(1f, fillSmoothingSpeed) * Time.unscaledDeltaTime);
        fillImage.fillAmount = Mathf.Lerp(fillImage.fillAmount, targetRatio, blend);
    }
}
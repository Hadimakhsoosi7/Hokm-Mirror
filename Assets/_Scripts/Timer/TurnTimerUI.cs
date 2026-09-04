using UnityEngine;
using UnityEngine.UI;

public class TurnTimerUI : MonoBehaviour
{
    [SerializeField] private Image[] playerFillImages;

    [Header("Presentation Smoothing")]
    [SerializeField, Min(0.05f)] private float authoritativeSnapThresholdSeconds = 0.35f;

    private TurnTimerManager _mgr;
    private float _totalDuration;
    private bool _isRunning;
    private bool _subscribed;
    private int _currentPlayerIndex = -1;
    private bool _hasVisualSample;
    private float _visualRemaining;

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
            _isRunning = true;
        }

        if (_isRunning)
        {
            // HOKM-009: display the deterministic timer instead of running a
            // second gameplay clock. The UI extrapolates only between
            // deterministic samples so the fill moves every rendered frame.
            float remaining = _mgr.Remaining;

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
            _visualRemaining = _mgr != null ? _mgr.Remaining : _totalDuration;
            _hasVisualSample = true;
        }

        if (_mgr != null && _mgr.IsRunning)
        {
            _totalDuration = _mgr.TotalDuration;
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
        _visualRemaining = Mathf.Max(0f, remaining);
        _hasVisualSample = true;
    }

    private void UpdateSmoothedDisplay(int playerIndex, float remaining)
    {
        if (playerFillImages == null || playerIndex < 0 || playerIndex >= playerFillImages.Length) return;

        Image fillImage = playerFillImages[playerIndex];
        if (fillImage == null || _totalDuration <= 0f) return;

        if (!_hasVisualSample)
        {
            _visualRemaining = Mathf.Max(0f, remaining);
            _hasVisualSample = true;
        }
        else
        {
            // Remaining is deterministic and therefore advances in simulation
            // ticks. Continue the visual countdown between those samples.
            float predictedRemaining = Mathf.Max(
                0f,
                _visualRemaining - Time.unscaledDeltaTime);

            // If authoritative time has moved clearly ahead, catch up downward.
            // Never snap upward: the fill must not refill within the same turn.
            if (predictedRemaining - remaining >=
                Mathf.Max(0.05f, authoritativeSnapThresholdSeconds))
            {
                _visualRemaining = Mathf.Max(0f, remaining);
            }
            else
            {
                _visualRemaining = predictedRemaining;
            }
        }

        fillImage.fillAmount = Mathf.Clamp01(_visualRemaining / _totalDuration);
    }
}

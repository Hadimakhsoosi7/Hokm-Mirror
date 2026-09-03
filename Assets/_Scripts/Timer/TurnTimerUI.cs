using UnityEngine;
using UnityEngine.UI;

public class TurnTimerUI : MonoBehaviour
{
    [SerializeField] private Image[] playerFillImages;

    private TurnTimerManager _mgr;
    private float _totalDuration;
    private bool _isRunning;
    private bool _subscribed;
    private int _currentPlayerIndex = -1;

    void OnEnable()
    {
        HideAll();
        TrySubscribe();
    }

    void OnDisable() => Unsubscribe();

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
            // second, render-time clock that can drift during catch-up.
            float remaining = _mgr.Remaining;

            if (_currentPlayerIndex >= 0 && _currentPlayerIndex < 4)
                UpdateDisplay(_currentPlayerIndex, remaining);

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
            playerFillImages[playerIndex].fillAmount = 1f;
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

        if (_currentPlayerIndex >= 0 && _currentPlayerIndex < 4)
            UpdateDisplay(_currentPlayerIndex, duration);
    }

    private void OnStopped()
    {
        _isRunning = false;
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

    private void UpdateDisplay(int playerIndex, float remaining)
    {
        if (playerFillImages == null || playerIndex >= playerFillImages.Length) return;
        if (playerFillImages[playerIndex] == null) return;
        if (_totalDuration <= 0f) return;

        float ratio = remaining / _totalDuration;
        playerFillImages[playerIndex].fillAmount = ratio;
    }
}

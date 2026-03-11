using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TurnTimerUI : MonoBehaviour
{
    [SerializeField] private GameObject timerPanel;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private Image fillImage;

    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color warningColor = Color.yellow;
    [SerializeField] private Color dangerColor = Color.red;

    private TurnTimerManager _mgr;
    private float _totalDuration;
    private float _startRealtime;
    private bool _isRunning;
    private bool _subscribed;

    // ═══════════════════════════════════════════
    void OnEnable()
    {
        if (timerPanel) timerPanel.SetActive(true);
        ShowIdle();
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
        }

        if (!_isRunning && _mgr != null && _mgr.IsRunning)
        {
            float rem = _mgr.Remaining;
            float tot = _mgr.TotalDuration;
            if (rem > 0f)
            {
                _totalDuration = tot;
                _startRealtime = Time.realtimeSinceStartup - (tot - rem);
                _isRunning = true;
            }
        }

        if (_isRunning)
        {
            float elapsed = Time.realtimeSinceStartup - _startRealtime;
            float remaining = Mathf.Max(0f, _totalDuration - elapsed);

            UpdateDisplay(remaining);

            if (remaining <= 0f)
            {
                _isRunning = false;
                ShowIdle();
            }
        }
    }
    // ═══════════════════════════════════════════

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
        UpdateDisplay(duration);
    }

    private void OnStopped()
    {
        _isRunning = false;
        ShowIdle();
    }

    private void ShowIdle()
    {
        if (timerText) timerText.text = "--";
        if (fillImage)
        {
            fillImage.fillAmount = 1f;
            fillImage.color = normalColor;
        }
    }

    private void UpdateDisplay(float remaining)
    {
        int seconds = Mathf.CeilToInt(remaining);   // ★ اینجا int بود نه in
        if (timerText) timerText.text = seconds.ToString();

        if (fillImage && _totalDuration > 0f)
        {
            float ratio = remaining / _totalDuration;
            fillImage.fillAmount = ratio;

            fillImage.color = remaining > 5f ? normalColor
                            : remaining > 3f ? warningColor
                            : dangerColor;
        }
    }

    [ContextMenu("Test Timer 15s")]
    public void TestTimer() => OnStarted(TimerType.PlayingCard, 15f);
}

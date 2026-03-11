using System;
using System.Collections;
using UnityEngine;

public class TurnTimerManager : MonoBehaviour
{
    // ── Singleton ──
    private static TurnTimerManager _i;
    public static TurnTimerManager I
    {
        get
        {
            if (_i == null) Debug.LogError("[TurnTimerManager] Instance is NULL!");
            return _i;
        }
    }

    // ── Events ──
    public event Action<TimerType, float> OnTimerStarted;
    public event Action<float, float> OnTimerTick;
    public event Action OnTimerStopped;
    public event Action<TimerType> OnTimerExpired;

    // ── State ──
    private ITimerCallback _callback;
    private TimerType _activeType;
    private float _total;
    private float _startRealtime;
    private bool _running;
    private Coroutine _co;

    public bool IsRunning => _running;
    public float TotalDuration => _total;
    public TimerType ActiveTimerType => _activeType;

    // ★ Remaining بر اساس realtime — حتی بدون فوکوس درسته
    public float Remaining => _running
        ? Mathf.Max(0f, _total - (Time.realtimeSinceStartup - _startRealtime))
        : 0f;

    void Awake()
    {
        if (_i != null && _i != this) { Destroy(gameObject); return; }
        _i = this;

        // ★ اجازه بده حتی بدون فوکوس هم اجرا بشه
        Application.runInBackground = true;
    }

    public void Initialize(ITimerCallback callback) => _callback = callback;

    public void StartTimer(TimerType type, float duration, ITimerCallback callback)
    {
        Stop();
        _activeType = type;
        _total = duration;
        _startRealtime = Time.realtimeSinceStartup;
        _callback = callback;
        _running = true;

        OnTimerStarted?.Invoke(type, duration);
        _co = StartCoroutine(CO_Countdown());
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        if (_co != null) { StopCoroutine(_co); _co = null; }
        OnTimerStopped?.Invoke();
    }

    private IEnumerator CO_Countdown()
    {
        // ★ از WaitForSecondsRealtime استفاده میکنیم — بدون فوکوس هم کار میکنه
        while (_running)
        {
            yield return new WaitForSecondsRealtime(0.1f);

            float elapsed = Time.realtimeSinceStartup - _startRealtime;
            float remaining = Mathf.Max(0f, _total - elapsed);

            OnTimerTick?.Invoke(remaining, _total);

            if (remaining <= 0f) break;
        }

        if (!_running) yield break; // Stop() زده شده

        _running = false;
        _co = null;

        OnTimerExpired?.Invoke(_activeType);
        OnTimerStopped?.Invoke();

        float grace = TurnTimerConfig.I != null ? TurnTimerConfig.I.gracePeriod : 1f;
        yield return new WaitForSecondsRealtime(grace);
        _callback?.OnTimerExpired(_activeType);
    }

    void OnDestroy()
    {
        Stop();
        OnTimerStarted = null;
        OnTimerTick = null;
        OnTimerStopped = null;
        OnTimerExpired = null;
        _callback = null;
        if (_i == this) _i = null;
    }
}

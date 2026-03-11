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
    private float _total, _elapsed;
    private bool _running;
    private Coroutine _co;

    public bool IsRunning => _running;
    public float Remaining => Mathf.Max(0f, _total - _elapsed);
    public float TotalDuration => _total;
    public TimerType ActiveTimerType => _activeType;

    void Awake()
    {
        if (_i != null && _i != this) { Destroy(gameObject); return; }
        _i = this;
    }

    public void Initialize(ITimerCallback callback) => _callback = callback;

    public void StartTimer(TimerType type, float duration, ITimerCallback callback)
    {
        Stop();
        _activeType = type;
        _total = duration;
        _elapsed = 0f;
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
        while (_elapsed < _total)
        {
            yield return new WaitForSeconds(0.1f);
            _elapsed += 0.1f;
            OnTimerTick?.Invoke(Mathf.Max(0f, _total - _elapsed), _total);
        }

        _running = false;
        _co = null;
        OnTimerExpired?.Invoke(_activeType);
        OnTimerStopped?.Invoke();

        float grace = TurnTimerConfig.I != null ? TurnTimerConfig.I.gracePeriod : 1f;
        yield return new WaitForSeconds(grace);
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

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
            if (_i == null)
            {
                // ۱. اول می‌گرده تو صحنه پیداش می‌کنه (حتی اگه Awake هنوز اجرا نشده باشه)
                _i = FindObjectOfType<TurnTimerManager>();

                // ۲. اگر واقعاً تو صحنه نبود، یکی همون لحظه می‌سازه تا بازی کرش نکنه!
                if (_i == null)
                {
                    GameObject go = new GameObject("[Auto] TurnTimerManager");
                    _i = go.AddComponent<TurnTimerManager>();
                    Debug.LogWarning("[TurnTimerManager] Was missing in scene! Auto-created.");
                }
            }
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
    private int _timerGeneration;

    public bool IsRunning => _running;
    public float TotalDuration => _total;
    public TimerType ActiveTimerType => _activeType;

    public float Remaining => _running
        ? Mathf.Max(0f, _total - (Time.realtimeSinceStartup - _startRealtime))
        : 0f;

    void Awake()
    {
        if (_i != null && _i != this) { Destroy(gameObject); return; }
        _i = this;

        Application.runInBackground = true;
    }

    public void Initialize(ITimerCallback callback) => _callback = callback;

    public void StartTimer(TimerType type, float duration, ITimerCallback callback)
    {
        Stop();

        int generation = ++_timerGeneration;
        _activeType = type;
        _total = duration;
        _startRealtime = Time.realtimeSinceStartup;
        _callback = callback;
        _running = true;

        // Store the coroutine before notifying listeners. A listener is allowed to
        // stop/restart the timer without leaving an untracked coroutine behind.
        _co = StartCoroutine(CO_Countdown(generation, type, callback));
        InvokeTimerEventSafely(OnTimerStarted, nameof(OnTimerStarted), type, duration);
    }

    public void Stop()
    {
        bool wasRunning = _running;

        // Expired timers remain inside their grace period while _running is false.
        // Invalidate and stop that coroutine as well, otherwise it can fire during
        // a newer player's turn.
        _timerGeneration++;
        _running = false;
        if (_co != null) { StopCoroutine(_co); _co = null; }

        if (wasRunning)
        {
            InvokeTimerEventSafely(OnTimerStopped, nameof(OnTimerStopped));
        }
    }

    private IEnumerator CO_Countdown(
        int generation,
        TimerType timerType,
        ITimerCallback callback)
    {
        while (_running && generation == _timerGeneration)
        {
            yield return new WaitForSecondsRealtime(0.1f);

            if (!_running || generation != _timerGeneration) yield break;

            float elapsed = Time.realtimeSinceStartup - _startRealtime;
            float remaining = Mathf.Max(0f, _total - elapsed);

            InvokeTimerEventSafely(OnTimerTick, nameof(OnTimerTick), remaining, _total);

            if (remaining <= 0f) break;
        }

        if (!_running || generation != _timerGeneration) yield break;

        _running = false;

        InvokeTimerEventSafely(OnTimerExpired, nameof(OnTimerExpired), timerType);
        InvokeTimerEventSafely(OnTimerStopped, nameof(OnTimerStopped));

        float grace = TurnTimerConfig.I != null ? TurnTimerConfig.I.gracePeriod : 1f;
        yield return new WaitForSecondsRealtime(grace);

        // StartTimer/Stop may have invalidated this timer while it was waiting in
        // the grace period. Never let a stale timeout act on the new game state.
        if (generation != _timerGeneration) yield break;

        _co = null;
        callback?.OnTimerExpired(timerType);
    }

    private void InvokeTimerEventSafely(Action handlers, string eventName)
    {
        if (handlers == null) return;

        foreach (Action handler in handlers.GetInvocationList())
        {
            try
            {
                handler();
            }
            catch (Exception exception)
            {
                LogTimerEventException(eventName, handler, exception);
            }
        }
    }

    private void InvokeTimerEventSafely<T>(Action<T> handlers, string eventName, T arg)
    {
        if (handlers == null) return;

        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(arg);
            }
            catch (Exception exception)
            {
                LogTimerEventException(eventName, handler, exception);
            }
        }
    }

    private void InvokeTimerEventSafely<T1, T2>(
        Action<T1, T2> handlers,
        string eventName,
        T1 arg1,
        T2 arg2)
    {
        if (handlers == null) return;

        foreach (Action<T1, T2> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(arg1, arg2);
            }
            catch (Exception exception)
            {
                LogTimerEventException(eventName, handler, exception);
            }
        }
    }

    private void LogTimerEventException(string eventName, Delegate handler, Exception exception)
    {
        string declaringType = handler.Method.DeclaringType != null
            ? handler.Method.DeclaringType.FullName
            : "UnknownType";

        Debug.LogError(
            $"[HOKM-001][TimerEvent:{eventName}] " +
            $"Subscriber {declaringType}.{handler.Method.Name} failed. " +
            $"Timer progression was preserved. Type={_activeType}, Running={_running}.");
        Debug.LogException(exception);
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

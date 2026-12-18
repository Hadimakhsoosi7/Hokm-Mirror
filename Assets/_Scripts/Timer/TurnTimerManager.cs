using System;
using UnityEngine;

public class TurnTimerManager : MonoBehaviour
{
    private const float PresentationTickInterval = 0.1f;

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
                    GameLog.LogWarning("[TurnTimerManager] Was missing in scene! Auto-created.");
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
    private Func<float> _gameTimeProvider;
    private TimerType _activeType;
    private float _total;
    private float _deadlineGameTime;
    private float _lastGameTime;
    private float _nextPresentationTickGameTime;
    private bool _running;
    private bool _zeroTickSent;
    private bool _callbackPending;
    private float _callbackDeadlineGameTime;
    private TimerType _pendingCallbackType;
    private ITimerCallback _pendingCallback;
    private int _pendingCallbackGeneration;
    private int _timerGeneration;

    public bool IsRunning => _running;
    public float TotalDuration => _total;
    public TimerType ActiveTimerType => _activeType;

    public float Remaining => _running
        ? Mathf.Max(0f, _deadlineGameTime - ReadGameTime())
        : 0f;

    public float DeadlineGameTime => _deadlineGameTime;
    internal static float ExpiryGraceSeconds => TurnTimerConfig.I != null
        ? Mathf.Max(0f, TurnTimerConfig.I.gracePeriod)
        : 1f;

    void Awake()
    {
        if (_i != null && _i != this) { Destroy(gameObject); return; }
        _i = this;

        Application.runInBackground = true;
    }

    public void Initialize(ITimerCallback callback, Func<float> gameTimeProvider)
    {
        Stop();
        _callback = callback;
        _gameTimeProvider = gameTimeProvider;
        _lastGameTime = ReadGameTime();
    }

    public void StartTimer(TimerType type, float duration, ITimerCallback callback)
    {
        Stop();

        ++_timerGeneration;
        _activeType = type;
        _total = Mathf.Max(0f, duration);
        _lastGameTime = ReadGameTime();
        _deadlineGameTime = _lastGameTime + _total;
        _nextPresentationTickGameTime = _lastGameTime;
        _zeroTickSent = false;
        _callback = callback;
        _running = true;

        InvokeTimerEventSafely(OnTimerStarted, nameof(OnTimerStarted), type, _total);
    }

    public void Stop()
    {
        bool wasRunning = _running;

        // Expired timers remain inside their grace period while _running is false.
        // Invalidate their pending callback as well, otherwise it can fire during
        // a newer player's turn.
        _timerGeneration++;
        _running = false;
        _callbackPending = false;
        _pendingCallback = null;

        if (wasRunning)
        {
            InvokeTimerEventSafely(OnTimerStopped, nameof(OnTimerStopped));
        }
    }

    public void AdvanceGameTime(float gameTime, bool deferExpiry)
    {
        _lastGameTime = gameTime;

        if (_callbackPending)
        {
            if (!deferExpiry)
            {
                DispatchPendingCallbackIfDue();
            }
            return;
        }

        if (!_running) return;

        float remaining = Mathf.Max(0f, _deadlineGameTime - _lastGameTime);
        bool reachedZeroForFirstTime = remaining <= 0f && !_zeroTickSent;

        if (_lastGameTime >= _nextPresentationTickGameTime || reachedZeroForFirstTime)
        {
            InvokeTimerEventSafely(OnTimerTick, nameof(OnTimerTick), remaining, _total);
            _nextPresentationTickGameTime = _lastGameTime + PresentationTickInterval;

            if (remaining <= 0f)
            {
                _zeroTickSent = true;
            }
        }

        if (remaining > 0f || deferExpiry) return;

        ScheduleExpiryCallback();
    }

    private void ScheduleExpiryCallback()
    {
        int generation = _timerGeneration;
        TimerType timerType = _activeType;
        ITimerCallback callback = _callback;

        _running = false;

        InvokeTimerEventSafely(OnTimerExpired, nameof(OnTimerExpired), timerType);
        InvokeTimerEventSafely(OnTimerStopped, nameof(OnTimerStopped));

        // An event listener may have stopped or restarted the timer.
        if (generation != _timerGeneration) return;

        _callbackPending = true;
        _callbackDeadlineGameTime = _lastGameTime + ExpiryGraceSeconds;
        _pendingCallbackType = timerType;
        _pendingCallback = callback;
        _pendingCallbackGeneration = generation;
    }

    private void DispatchPendingCallbackIfDue()
    {
        if (!_callbackPending || _lastGameTime < _callbackDeadlineGameTime) return;

        int generation = _pendingCallbackGeneration;
        TimerType timerType = _pendingCallbackType;
        ITimerCallback callback = _pendingCallback;

        _callbackPending = false;
        _pendingCallback = null;

        // StartTimer/Stop invalidates the generation before a stale timeout can
        // act on a newer phase or player turn.
        if (generation == _timerGeneration)
        {
            callback?.OnTimerExpired(timerType);
        }
    }

    private float ReadGameTime()
    {
        return _gameTimeProvider != null ? _gameTimeProvider() : _lastGameTime;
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
        _gameTimeProvider = null;
        if (_i == this) _i = null;
    }
}

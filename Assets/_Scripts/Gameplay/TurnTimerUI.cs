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

    private float totalDuration, remainingTime;
    private bool isActive, subscribed;

    void OnEnable() => Subscribe();
    void OnDisable() => Unsubscribe();

    void Update()
    {
        if (!subscribed) Subscribe();
        if (!isActive) return;

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            isActive = false;
            UpdateDisplay(0f);
            if (timerPanel) timerPanel.SetActive(false);
            return;
        }
        UpdateDisplay(remainingTime);
    }

    private void Subscribe()
    {
        if (subscribed) return;
        var m = TurnTimerManager.I;
        if (m == null) return;

        m.OnTimerStarted += OnStarted;
        m.OnTimerTick += OnTick;
        m.OnTimerExpired += OnExpired;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        var m = TurnTimerManager.I;
        if (m == null) return;

        m.OnTimerStarted -= OnStarted;
        m.OnTimerTick -= OnTick;
        m.OnTimerExpired -= OnExpired;
        subscribed = false;
    }

    private void OnStarted(TimerType type, float duration)
    {
        totalDuration = duration;
        remainingTime = duration;
        isActive = true;
        if (timerPanel) timerPanel.SetActive(true);
        UpdateDisplay(duration);
    }

    private void OnTick(float remaining, float total) { }

    private void OnExpired(TimerType type)
    {
        isActive = false;
        if (timerPanel) timerPanel.SetActive(false);
    }

    private void UpdateDisplay(float t)
    {
        if (timerText) timerText.text = Mathf.CeilToInt(t).ToString();

        if (fillImage && totalDuration > 0f)
        {
            fillImage.fillAmount = t / totalDuration;
            fillImage.color = t > 5f ? normalColor : t > 3f ? warningColor : dangerColor;
        }
    }

    [ContextMenu("Test Timer 15s")]
    public void TestTimer() => OnStarted(TimerType.PlayingCard, 15f);
}

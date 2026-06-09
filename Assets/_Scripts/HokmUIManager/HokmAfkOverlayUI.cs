using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HokmAfkOverlayUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject overlayPanel; 
    [SerializeField] private TextMeshProUGUI countdownText;      
    [SerializeField] private Button returnButton;     

    private HokmGameSession gameSession;
    private Coroutine countdownCoroutine;

    private void Awake()
    {
        // غیرفعال کردن پنل در ابتدای بازی
        if (overlayPanel != null) overlayPanel.SetActive(false);

        if (returnButton != null)
            returnButton.onClick.AddListener(OnReturnButtonClicked);
    }

    private void Start()
    {
        gameSession = FindObjectOfType<HokmGameSession>();

        if (gameSession != null)
        {
            // سابسکرایب کردن به رویداد تعلیق بازیکن
            gameSession.OnLocalPlayerAfkStateChanged += HandleAfkStateChanged;
        }
    }

    private void OnDestroy()
    {
        if (gameSession != null)
        {
            gameSession.OnLocalPlayerAfkStateChanged -= HandleAfkStateChanged;
        }
    }

    private void HandleAfkStateChanged(bool isAfk)
    {
        if (overlayPanel == null) return;

        if (isAfk)
        {
            overlayPanel.SetActive(true);

            if (countdownCoroutine != null) StopCoroutine(countdownCoroutine);
            countdownCoroutine = StartCoroutine(IE_StartVisualCountdown());
        }
        else
        {
            overlayPanel.SetActive(false);
            if (countdownCoroutine != null) StopCoroutine(countdownCoroutine);
        }
    }

    private IEnumerator IE_StartVisualCountdown()
    {
        float remainingTime = gameSession != null ? gameSession.afkKickTimeout : 60f;

        while (remainingTime > 0)
        {
            if (countdownText != null)
            {
                countdownText.text = $"تا {Mathf.CeilToInt(remainingTime)} ثانیه دیگر از میز خارج خواهید شد";
            }

            yield return new WaitForSecondsRealtime(1f);
            remainingTime -= 1f;
        }

        if (countdownText != null) countdownText.text = "در حال خروج از بازی...";
    }

    private void OnReturnButtonClicked()
    {
        if (gameSession != null)
        {
            gameSession.RequestReturnFromAfk();
        }
    }
}
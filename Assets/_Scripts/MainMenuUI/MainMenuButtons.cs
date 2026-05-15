using UnityEngine;

public class MainMenuButtons : MonoBehaviour
{
    [Header("Panels")]
    public RectTransform mainMenuPanel;
    public RectTransform gameTablesPanel;
    public RectTransform dorhamiPanel;
    public RectTransform privateTablePanel;

    [Header("Settings")]
    public float slideDuration = 0.3f;

    private float screenWidth;

    void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        screenWidth = canvas.GetComponent<RectTransform>().rect.width;

        mainMenuPanel.anchoredPosition = Vector2.zero;

        gameTablesPanel.anchoredPosition = new Vector2(screenWidth, 0);
        gameTablesPanel.gameObject.SetActive(false);

        dorhamiPanel.anchoredPosition = new Vector2(screenWidth, 0);
        dorhamiPanel.gameObject.SetActive(false);

        privateTablePanel.anchoredPosition = new Vector2(screenWidth, 0);
        privateTablePanel.gameObject.SetActive(false);
    }

    public void OnPlayClicked()
    {
        gameTablesPanel.gameObject.SetActive(true);
        gameTablesPanel.anchoredPosition = new Vector2(screenWidth, 0);

        LeanTween.moveX(mainMenuPanel, -screenWidth, slideDuration).setEase(LeanTweenType.easeInOutQuad);
        LeanTween.moveX(gameTablesPanel, 0, slideDuration).setEase(LeanTweenType.easeInOutQuad);

        PlayClickSound();
    }

    public void OnDorhamiClicked()
    {
        dorhamiPanel.gameObject.SetActive(true);
        dorhamiPanel.anchoredPosition = new Vector2(screenWidth, 0);

        LeanTween.moveX(mainMenuPanel, -screenWidth, slideDuration).setEase(LeanTweenType.easeInOutQuad);
        LeanTween.moveX(dorhamiPanel, 0, slideDuration).setEase(LeanTweenType.easeInOutQuad);

        PlayClickSound();
    }

    public void OnPrivateTableClicked()
    {
        privateTablePanel.gameObject.SetActive(true);
        privateTablePanel.anchoredPosition = new Vector2(screenWidth, 0);

        LeanTween.moveX(mainMenuPanel, -screenWidth, slideDuration).setEase(LeanTweenType.easeInOutQuad);
        LeanTween.moveX(privateTablePanel, 0, slideDuration).setEase(LeanTweenType.easeInOutQuad);

        PlayClickSound();
    }

    public void OnBackClicked()
    {
        LeanTween.moveX(mainMenuPanel, 0, slideDuration).setEase(LeanTweenType.easeInOutQuad);

        if (gameTablesPanel.gameObject.activeSelf)
        {
            LeanTween.moveX(gameTablesPanel, screenWidth, slideDuration)
                     .setEase(LeanTweenType.easeInOutQuad)
                     .setOnComplete(() => gameTablesPanel.gameObject.SetActive(false));
        }
        if (dorhamiPanel.gameObject.activeSelf)
        {
            LeanTween.moveX(dorhamiPanel, screenWidth, slideDuration)
                     .setEase(LeanTweenType.easeInOutQuad)
                     .setOnComplete(() => dorhamiPanel.gameObject.SetActive(false));
        }
        if (privateTablePanel.gameObject.activeSelf)
        {
            LeanTween.moveX(privateTablePanel, screenWidth, slideDuration)
                     .setEase(LeanTweenType.easeInOutQuad)
                     .setOnComplete(() => privateTablePanel.gameObject.SetActive(false));
        }

        PlayClickSound();
    }

    public void CloseAllSubPanels()
    {
        LeanTween.cancel(mainMenuPanel);
        LeanTween.cancel(gameTablesPanel);
        LeanTween.cancel(dorhamiPanel);
        LeanTween.cancel(privateTablePanel);

        if (gameTablesPanel.gameObject.activeSelf)
        {
            gameTablesPanel.anchoredPosition = new Vector2(screenWidth, 0);
            gameTablesPanel.gameObject.SetActive(false);
        }
        if (dorhamiPanel.gameObject.activeSelf)
        {
            dorhamiPanel.anchoredPosition = new Vector2(screenWidth, 0);
            dorhamiPanel.gameObject.SetActive(false);
        }
        if (privateTablePanel.gameObject.activeSelf)
        {
            privateTablePanel.anchoredPosition = new Vector2(screenWidth, 0);
            privateTablePanel.gameObject.SetActive(false);
        }

        mainMenuPanel.anchoredPosition = Vector2.zero;
    }

    private void PlayClickSound()
    {
        if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.PlaySound("Click");
        }
    }
}
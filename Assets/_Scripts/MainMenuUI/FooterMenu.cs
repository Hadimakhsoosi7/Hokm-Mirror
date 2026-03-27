using UnityEngine;

public class FooterMenu : MonoBehaviour
{
    [Header("Panels")]
    public RectTransform homePanel;
    public RectTransform shopPanel;
    public RectTransform clanPanel;

    [Header("Animators")]
    public Animator homeAnimator;
    public Animator shopAnimator;
    public Animator clanAnimator;

    [Header("Settings")]
    public float slideDuration = 0.3f;
    public MainMenuButtons mainMenuButtons;

    private int currentTab = 1;
    private float screenWidth;

    void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        screenWidth = canvas.GetComponent<RectTransform>().rect.width;

        homePanel.anchoredPosition = Vector2.zero;
        homePanel.gameObject.SetActive(true);

        shopPanel.anchoredPosition = new Vector2(-screenWidth, 0);
        shopPanel.gameObject.SetActive(false);

        clanPanel.anchoredPosition = new Vector2(screenWidth, 0);
        clanPanel.gameObject.SetActive(false);

        homeAnimator.enabled = false;
        shopAnimator.enabled = false;
        clanAnimator.enabled = false;
    }

    public void OnShopClicked() => OpenTab(0);
    public void OnHomeClicked() => OpenTab(1);
    public void OnClanClicked() => OpenTab(2);


    void OpenTab(int tabIndex)
    {
        if (currentTab == tabIndex) return;

        if (mainMenuButtons != null)
        {
            mainMenuButtons.CloseAllSubPanels();
        }

        RectTransform oldPanel = GetPanel(currentTab);
        RectTransform newPanel = GetPanel(tabIndex);

        GetAnimator(currentTab).enabled = true;
        GetAnimator(currentTab).SetTrigger("Reverse");
        GetAnimator(tabIndex).enabled = true;
        GetAnimator(tabIndex).SetTrigger("Forward");

        float direction = tabIndex > currentTab ? 1 : -1;

        newPanel.gameObject.SetActive(true);
        newPanel.anchoredPosition = new Vector2(direction * screenWidth, 0);

        LeanTween.moveX(oldPanel, -direction * screenWidth, slideDuration)
                 .setEase(LeanTweenType.easeInOutQuad)
                 .setOnComplete(() => oldPanel.gameObject.SetActive(false));

        LeanTween.moveX(newPanel, 0, slideDuration)
                 .setEase(LeanTweenType.easeInOutQuad);

        currentTab = tabIndex;
    }

    RectTransform GetPanel(int index)
    {
        return index == 0 ? shopPanel : index == 1 ? homePanel : clanPanel;
    }

    Animator GetAnimator(int index)
    {
        return index == 0 ? shopAnimator : index == 1 ? homeAnimator : clanAnimator;
    }
}

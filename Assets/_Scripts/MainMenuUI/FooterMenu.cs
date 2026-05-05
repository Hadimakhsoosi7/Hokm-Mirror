using UnityEngine;
using UnityEngine.EventSystems;

public class FooterMenu : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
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
    public float swipeThreshold = 100f; // حداقل فاصله برای تشخیص swipe
    public MainMenuButtons mainMenuButtons;

    private int currentTab = 1; // 0: Shop, 1: Home, 2: Clan
    private float screenWidth;
    private Vector2 dragStartPosition;
    private bool isDragging = false;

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

    // شروع درگ (کشیدن)
    public void OnBeginDrag(PointerEventData eventData)
    {
        dragStartPosition = eventData.position;
        isDragging = true;
    }

    // حین درگ
    public void OnDrag(PointerEventData eventData)
    {
        // اختیاری: می‌تونید پنل‌ها رو همزمان با کشیدن حرکت بدید
        // فعلاً خالی می‌ذاریم
    }

    // پایان درگ
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging) return;
        isDragging = false;

        Vector2 dragDelta = eventData.position - dragStartPosition;
        float horizontalSwipe = dragDelta.x;

        // تشخیص swipe به چپ یا راست
        if (Mathf.Abs(horizontalSwipe) > swipeThreshold)
        {
            if (horizontalSwipe > 0)
            {
                // Swipe به راست -> تب قبلی
                SwipeToPrevious();
            }
            else
            {
                // Swipe به چپ -> تب بعدی
                SwipeToNext();
            }
        }
    }

    public void SwipeToNext()
    {
        switch (currentTab)
        {
            case 0: // Shop -> Home
                OpenTab(1);
                break;
            case 1: // Home -> Clan
                OpenTab(2);
                break;
            case 2: // Clan (آخرین تب، می‌تونید کاری نکنید یا به اول برگرده)
                // OpenTab(0); // اگر می‌خواهید چرخشی باشه
                break;
        }
    }

    public void SwipeToPrevious()
    {
        switch (currentTab)
        {
            case 0: // Shop (اولین تب)
                // OpenTab(2); // اگر می‌خواهید چرخشی باشه
                break;
            case 1: // Home -> Shop
                OpenTab(0);
                break;
            case 2: // Clan -> Home
                OpenTab(1);
                break;
        }
    }

    // متدهای کلیک (همان قبلی)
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
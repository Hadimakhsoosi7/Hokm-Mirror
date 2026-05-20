using UnityEngine;
using System.Collections.Generic;

public class FooterMenu : MonoBehaviour
{
    // این متغیر تعریف شده بود ولی مقداردهی نمی‌شد!
    public static FooterMenu Instance;

    [Header("Panels")]
    public RectTransform shopPanel;
    public RectTransform homePanel;
    public RectTransform clanPanel;

    [Header("Animators")]
    public Animator shopAnimator;
    public Animator homeAnimator;
    public Animator clanAnimator;

    [Header("Settings")]
    public float slideDuration = 0.3f;
    public float swipeThreshold = 0.2f;
    public float dragStartThreshold = 15f;
    public MainMenuButtons mainMenuButtons;

    [Header("Footer Animation")]
    public RectTransform footerContainer;
    public float footerVisibleY = 0f;
    public float footerHiddenY = -300f;
    public float footerSlideDuration = 0.15f;
    private bool isFooterVisible = true;

    [Header("Blocking Panels")]
    public List<GameObject> blockingPanels;

    [Header("Auto-Close Panels")]
    public List<GameObject> autoClosePanels;

    private int currentTab = 1;
    private float screenWidth;
    private float canvasScaleFactor;

    private Vector2 touchStartPosition;
    private bool isTrackingTouch = false;
    private bool isDraggingHorizontal = false;
    private float currentDragOffset = 0f;

    // ==========================================
    // این تابع اضافه شد تا متغیر Instance پر شود
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }
    // ==========================================

    void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        screenWidth = canvas.GetComponent<RectTransform>().rect.width;
        canvasScaleFactor = canvas.scaleFactor;

        shopPanel.gameObject.SetActive(true);
        homePanel.gameObject.SetActive(true);
        clanPanel.gameObject.SetActive(true);

        UpdatePanelsPosition(0);

        if (homeAnimator) homeAnimator.enabled = false;
        if (shopAnimator) shopAnimator.enabled = false;
        if (clanAnimator) clanAnimator.enabled = false;

        if (footerContainer != null)
        {
            footerContainer.anchoredPosition = new Vector2(footerContainer.anchoredPosition.x, footerVisibleY);
        }
    }

    void Update()
    {
        bool shouldHideFooter = IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen();

        if (shouldHideFooter && isFooterVisible)
        {
            HideFooter();
        }
        else if (!shouldHideFooter && !isFooterVisible)
        {
            ShowFooter();
        }

        if (IsAnyBlockingPanelActive())
        {
            if (isDraggingHorizontal) ReleaseDrag();
            isTrackingTouch = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            touchStartPosition = Input.mousePosition;
            isTrackingTouch = true;
            isDraggingHorizontal = false;
        }

        if (Input.GetMouseButton(0))
        {
            if (isTrackingTouch)
            {
                Vector2 delta = (Vector2)Input.mousePosition - touchStartPosition;

                if (delta.magnitude > dragStartThreshold)
                {
                    isTrackingTouch = false;

                    if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                    {
                        isDraggingHorizontal = true;
                        touchStartPosition = Input.mousePosition;

                        if (!shouldHideFooter)
                        {
                            LeanTween.cancel(shopPanel);
                            LeanTween.cancel(homePanel);
                            LeanTween.cancel(clanPanel);
                        }
                    }
                }
            }

            if (isDraggingHorizontal)
            {
                float dragDeltaX = (Input.mousePosition.x - touchStartPosition.x) / canvasScaleFactor;
                currentDragOffset = dragDeltaX;

                if (!shouldHideFooter)
                {
                    if (currentTab == 0 && dragDeltaX > 0) dragDeltaX /= 3f;
                    if (currentTab == 2 && dragDeltaX < 0) dragDeltaX /= 3f;
                    UpdatePanelsPosition(currentDragOffset);
                }
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            isTrackingTouch = false;
            if (isDraggingHorizontal)
            {
                ReleaseDrag();
            }
        }
    }

    private void HideFooter()
    {
        if (footerContainer == null) return;
        isFooterVisible = false;
        LeanTween.cancel(footerContainer.gameObject);
        LeanTween.value(footerContainer.gameObject, footerContainer.anchoredPosition.y, footerHiddenY, footerSlideDuration)
            .setOnUpdate((float y) => {
                footerContainer.anchoredPosition = new Vector2(footerContainer.anchoredPosition.x, y);
            }).setEase(LeanTweenType.easeOutQuad);
    }

    private void ShowFooter()
    {
        if (footerContainer == null) return;
        isFooterVisible = true;
        LeanTween.cancel(footerContainer.gameObject);
        LeanTween.value(footerContainer.gameObject, footerContainer.anchoredPosition.y, footerVisibleY, footerSlideDuration)
            .setOnUpdate((float y) => {
                footerContainer.anchoredPosition = new Vector2(footerContainer.anchoredPosition.x, y);
            }).setEase(LeanTweenType.easeOutQuad);
    }

    private bool IsAnySubPanelOpen()
    {
        if (mainMenuButtons == null) return false;

        return mainMenuButtons.gameTablesPanel.gameObject.activeSelf ||
               mainMenuButtons.dorhamiPanel.gameObject.activeSelf ||
               mainMenuButtons.privateTablePanel.gameObject.activeSelf;
    }

    private bool IsAnyAutoClosePanelOpen()
    {
        if (autoClosePanels == null) return false;

        foreach (GameObject panel in autoClosePanels)
        {
            if (panel != null && panel.activeSelf) return true;
        }
        return false;
    }

    private void ReleaseDrag()
    {
        isDraggingHorizontal = false;
        float thresholdDistance = screenWidth * swipeThreshold;

        if (IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen())
        {
            if (Mathf.Abs(currentDragOffset) > thresholdDistance)
            {
                if (IsAnySubPanelOpen()) mainMenuButtons.OnBackClicked();
                CloseAutoClosePanels();
            }

            currentDragOffset = 0f;
            return;
        }

        int previousTab = currentTab;

        if (currentDragOffset > thresholdDistance && currentTab > 0)
        {
            currentTab--;
        }
        else if (currentDragOffset < -thresholdDistance && currentTab < 2)
        {
            currentTab++;
        }

        if (previousTab != currentTab)
        {
            TriggerAnimators(previousTab, currentTab);

            if (UIAudioManager.Instance != null)
                UIAudioManager.Instance.PlaySound("Swipe");
        }

        SnapToTab(currentTab);
        currentDragOffset = 0f;
    }

    private void UpdatePanelsPosition(float offset)
    {
        shopPanel.anchoredPosition = new Vector2((0 - currentTab) * screenWidth + offset, 0);
        homePanel.anchoredPosition = new Vector2((1 - currentTab) * screenWidth + offset, 0);
        clanPanel.anchoredPosition = new Vector2((2 - currentTab) * screenWidth + offset, 0);
    }

    private void SnapToTab(int tabIndex)
    {
        float targetShopX = (0 - tabIndex) * screenWidth;
        float targetHomeX = (1 - tabIndex) * screenWidth;
        float targetClanX = (2 - tabIndex) * screenWidth;

        LeanTween.moveX(shopPanel, targetShopX, slideDuration).setEase(LeanTweenType.easeOutCubic);
        LeanTween.moveX(homePanel, targetHomeX, slideDuration).setEase(LeanTweenType.easeOutCubic);
        LeanTween.moveX(clanPanel, targetClanX, slideDuration).setEase(LeanTweenType.easeOutCubic);
    }

    private void TriggerAnimators(int oldIndex, int newIndex)
    {
        Animator oldAnim = GetAnimator(oldIndex);
        Animator newAnim = GetAnimator(newIndex);

        if (oldAnim) { oldAnim.enabled = true; oldAnim.SetTrigger("Reverse"); }
        if (newAnim) { newAnim.enabled = true; newAnim.SetTrigger("Forward"); }
    }

    Animator GetAnimator(int index)
    {
        return index == 0 ? shopAnimator : index == 1 ? homeAnimator : clanAnimator;
    }

    public void OnShopClicked() => OpenTab(0);
    public void OnHomeClicked() => OpenTab(1);
    public void OnClanClicked() => OpenTab(2);

    private void OpenTab(int tabIndex)
    {
        // ==========================================
        // این دو خط رو آوردیم قبل از if تا همیشه اجرا بشن
        // اینطوری هر پنل مزاحمی که باز باشه سریع بسته میشه
        CloseAutoClosePanels();
        if (mainMenuButtons != null) mainMenuButtons.CloseAllSubPanels();

        if (currentTab == tabIndex) return;
        // ==========================================

        TriggerAnimators(currentTab, tabIndex);
        currentTab = tabIndex;
        SnapToTab(currentTab);

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlaySound("Swipe");
    }

    private bool IsAnyBlockingPanelActive()
    {
        if (blockingPanels == null) return false;

        foreach (GameObject panel in blockingPanels)
        {
            if (panel != null && panel.activeInHierarchy) return true;
        }
        return false;
    }

    private void CloseAutoClosePanels()
    {
        if (autoClosePanels == null) return;

        foreach (GameObject panel in autoClosePanels)
        {
            if (panel != null && panel.activeSelf)
            {
                panel.SetActive(false);
            }
        }
    }
}
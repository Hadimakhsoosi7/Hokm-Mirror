using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.EventSystems; // این بخش برای سیستم استاندارد لمس اضافه شد

public class FooterMenu : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler
{
    public static FooterMenu Instance;

    [Header("Panels")]
    public RectTransform shopPanel;
    public RectTransform homePanel;
    public RectTransform clanPanel;
    public RectTransform cosmeticsPanel;
    public RectTransform socialPanel;

    [Header("Animators")]
    public Animator shopAnimator;
    public Animator homeAnimator;
    public Animator clanAnimator;
    public Animator cosmeticsAnimator;
    public Animator socialAnimator;

    [System.Serializable]
    public class FooterBackground
    {
        public Image image;
        public Animator animator;
    }

    [Header("Footer Backgrounds")]
    public FooterBackground shopBackground = new FooterBackground();
    public FooterBackground homeBackground = new FooterBackground();
    public FooterBackground clanBackground = new FooterBackground();
    public FooterBackground cosmeticsBackground = new FooterBackground();
    public FooterBackground socialBackground = new FooterBackground();

    [Header("Footer Background Sprites")]
    public Sprite defaultBackgroundSprite;
    public Sprite selectedBackgroundSprite;

    [Header("Settings")]
    public float slideDuration = 0.35f; // زمان کمی بیشتر شد تا نرمی انیمیشن بهتر دیده شود
    public float swipeThreshold = 0.2f;
    public float fastSwipeVelocity = 800f; // سرعت لازم برای یک سوایپ سریع و کوتاه
    public MainMenuButtons mainMenuButtons;

    [Header("Footer Animation")]
    public RectTransform footerContainer;
    public float footerVisibleY = 0f;
    public float footerHiddenY = -300f;
    public float footerSlideDuration = 0.15f;
    [SerializeField] private GameObject fullScreenVoicePanel;
    private CanvasGroup fullScreenFooterGroup;
    private bool isFooterVisible = true;

    [Header("Blocking Panels")]
    public List<GameObject> blockingPanels;

    [Header("Auto-Close Panels")]
    public List<GameObject> autoClosePanels;

    [Header("Game header")]
    public RectTransform gameHeader;
    public float headerSlideDuration = .25f;
    private Vector2 headerHome;
    private bool headerHidden;
    private int headerTween = -1;
    private Coroutine panelWindowRoutine;
    private readonly Canvas[] tabCanvases = new Canvas[5];
    private readonly GraphicRaycaster[] tabRaycasters = new GraphicRaycaster[5];
    private int dragNeighbor = -1;

    private int currentTab = 2;
    public int CurrentTab => currentTab;
    internal bool IsShopVisible => currentTab == 0 && tabCanvases[0] != null && tabCanvases[0].isActiveAndEnabled;
    internal bool IsPalaceTabSelected => currentTab == 1;
    internal bool CanArrangePalace => IsPalaceTabSelected && !isDragging && !IsTutorialBlocked &&
        !(tutorialGuide && tutorialGuide.IsShowing) && !IsPalaceUpgradeRequired;
    private bool EditingPalace => palaceInventory && palaceInventory.EditingLayout;
    private bool IsFullScreenVoiceOpen => currentTab == 3 && fullScreenVoicePanel != null &&
        fullScreenVoicePanel.activeInHierarchy;
    internal bool IsHomeTabSelected => currentTab == 2;
    internal bool IsHomePageVisible => IsHomeTabSelected && isFooterVisible;
    internal static event System.Action FooterVisibilityChanged;
    internal bool IsTutorialBlocked => IsAnyBlockingPanelActive() || IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen();
    internal static event System.Action TabChanged;
    private PalaceInventoryView palaceInventory;
    private PalaceTutorialGuide tutorialGuide;
    private bool IsPalaceUpgradeRequired => palaceInventory && palaceInventory.IsUpgradeRequired;
    private float screenWidth;
    private float canvasScaleFactor;

    private float dragStartTime; // برای محاسبه سرعت سوایپ
    private bool isDragging = false;
    private int dragPointerId;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        screenWidth = canvas.GetComponent<RectTransform>().rect.width;
        canvasScaleFactor = canvas.scaleFactor;

        // Isolate animated tabs from the header, footer and popup canvas.
        for (int index = 0; index < tabCanvases.Length; index++)
        {
            var panel = GetPanel(index).gameObject;
            if (!panel.TryGetComponent(out Canvas tabCanvas)) tabCanvas = panel.AddComponent<Canvas>();
            tabCanvas.additionalShaderChannels = canvas.additionalShaderChannels;
            tabCanvases[index] = tabCanvas;
            if (!panel.TryGetComponent(out GraphicRaycaster raycaster)) raycaster = panel.AddComponent<GraphicRaycaster>();
            tabRaycasters[index] = raycaster;
        }
        palaceInventory = cosmeticsPanel.GetComponent<PalaceInventoryView>();
        tutorialGuide = GetComponent<PalaceTutorialGuide>();

        if (gameHeader != null) headerHome = gameHeader.anchoredPosition;
        UpdatePanelsPosition(0);
        // The palace and social badges need their initial subscriptions on Home.
        cosmeticsPanel.gameObject.SetActive(true);
        socialPanel.gameObject.SetActive(true);
        ShowTabs(currentTab);

        if (homeAnimator) homeAnimator.enabled = false;
        if (shopAnimator) shopAnimator.enabled = false;
        if (clanAnimator) clanAnimator.enabled = false;
        if (cosmeticsAnimator) cosmeticsAnimator.enabled = false;
        if (socialAnimator) socialAnimator.enabled = false;

        for (int index = 0; index < 5; index++)
        {
            FooterBackground background = GetBackground(index);
            if (background != null && background.animator)
                background.animator.enabled = false;
            UpdateBackground(index, false, false);
        }

        if (footerContainer != null)
        {
            footerContainer.anchoredPosition = new Vector2(footerContainer.anchoredPosition.x, footerVisibleY);
            if (fullScreenVoicePanel != null)
                fullScreenFooterGroup = footerContainer.gameObject.AddComponent<CanvasGroup>();
        }

        // Start on the default tab (Home). Uses the exact same GetAnimator() +
        // enable/SetTrigger("Forward") logic that TriggerAnimators() uses for every
        // other tab - the only difference is there's no previous tab to "Reverse",
        // since Home (currentTab) is active by default when the menu scene starts.
        Animator defaultAnim = GetAnimator(currentTab);
        if (defaultAnim)
        {
            defaultAnim.enabled = true;
            defaultAnim.SetTrigger("Forward");
        }
        UpdateBackground(currentTab, true, true);
    }

    void Update()
    {
        UpdateHeader();
        bool voiceOpen = IsFullScreenVoiceOpen;
        if (fullScreenFooterGroup != null && fullScreenFooterGroup.blocksRaycasts == voiceOpen)
        {
            fullScreenFooterGroup.alpha = voiceOpen ? 0f : 1f;
            fullScreenFooterGroup.interactable = !voiceOpen;
            fullScreenFooterGroup.blocksRaycasts = !voiceOpen;
        }
        bool shouldHideFooter = voiceOpen || EditingPalace || IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen();

        if (shouldHideFooter && isFooterVisible)
        {
            HideFooter();
        }
        else if (!shouldHideFooter && !isFooterVisible)
        {
            ShowFooter();
        }

        // بخش Input.GetMouseButton کلاً از اینجا حذف شد تا پرفورمنس بالا برود
    }

    // ==========================================
    // پیاده‌سازی سیستم رویدادهای UI یونیتی
    // ==========================================

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isDragging || EditingPalace || (tutorialGuide && tutorialGuide.IsShowing) || IsPalaceUpgradeRequired || IsAnyBlockingPanelActive()) return;

        isDragging = true;
        dragPointerId = eventData.pointerId;
        dragStartTime = Time.time; // ثبت زمان شروع لمس

        if (!IsAnySubPanelOpen() && !IsAnyAutoClosePanelOpen())
        {
            if (panelWindowRoutine != null) StopCoroutine(panelWindowRoutine);
            panelWindowRoutine = null;
            LeanTween.cancel(shopPanel);
            LeanTween.cancel(homePanel);
            LeanTween.cancel(clanPanel);
            LeanTween.cancel(cosmeticsPanel); LeanTween.cancel(socialPanel);
            UpdatePanelsPosition(0);
            dragNeighbor = -1;
            ShowTabs(currentTab);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != dragPointerId || (tutorialGuide && tutorialGuide.IsShowing) || IsPalaceUpgradeRequired ||
            IsAnyBlockingPanelActive() || IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen()) return;

        float dragDeltaX = (eventData.position.x - eventData.pressPosition.x) / canvasScaleFactor;

        // ایجاد مقاومت فنری (Rubber-band effect) در لبه‌های منو (تب اول و آخر)
        if ((currentTab == 0 && dragDeltaX > 0) || (currentTab == 4 && dragDeltaX < 0))
        {
            dragDeltaX /= 3f;
        }

        int neighbor = currentTab + (dragDeltaX < 0f ? 1 : -1);
        if (neighbor < 0 || neighbor >= tabCanvases.Length) neighbor = -1;
        if (neighbor != dragNeighbor)
        {
            dragNeighbor = neighbor;
            ShowTabs(currentTab, neighbor);
        }
        GetPanel(currentTab).anchoredPosition = new Vector2(dragDeltaX, 0);
        if (neighbor >= 0)
            GetPanel(neighbor).anchoredPosition = new Vector2((neighbor - currentTab) * screenWidth + dragDeltaX, 0);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != dragPointerId) return;
        isDragging = false;
        if (IsFullScreenVoiceOpen || (tutorialGuide && tutorialGuide.IsShowing) || IsPalaceUpgradeRequired)
        {
            SnapToTab(currentTab);
            return;
        }

        float dragDeltaX = (eventData.position.x - eventData.pressPosition.x) / canvasScaleFactor;
        float dragDuration = Mathf.Max(.001f, Time.time - dragStartTime);
        float swipeVelocity = dragDeltaX / dragDuration; // محاسبه سرعت دست کاربر

        if (IsAnySubPanelOpen() || IsAnyAutoClosePanelOpen())
        {
            // اگر کاربر مسافت زیاد یا با سرعت بالایی سوایپ کرد، پنل‌ها بسته شوند
            if (Mathf.Abs(dragDeltaX) > screenWidth * swipeThreshold || Mathf.Abs(swipeVelocity) > fastSwipeVelocity)
            {
                if (IsAnySubPanelOpen()) mainMenuButtons.OnBackClicked();
                CloseAutoClosePanels();
            }
            return;
        }

        int previousTab = currentTab;
        bool movedToNextTab = false;

        // شرط اصلی: آیا مسافت کافی طی شده؟ **یا** سرعت پرتاب انگشت بالا بوده؟
        if (dragDeltaX < -screenWidth * swipeThreshold || swipeVelocity < -fastSwipeVelocity)
        {
            if (currentTab < 4)
            {
                currentTab++;
                movedToNextTab = true;
            }
        }
        else if (dragDeltaX > screenWidth * swipeThreshold || swipeVelocity > fastSwipeVelocity)
        {
            if (currentTab > 0)
            {
                currentTab--;
                movedToNextTab = true;
            }
        }

        if (movedToNextTab && previousTab != currentTab)
        {
            TriggerAnimators(previousTab, currentTab);

            if (UIAudioManager.Instance != null)
                UIAudioManager.Instance.PlaySound("Swipe");
        }

        SnapToTab(currentTab, previousTab);
        if (previousTab != currentTab) TabChanged?.Invoke();
    }

    // ==========================================

    // Cancel without committing a swipe or changing the selected tab.
    internal void CancelDrag(int? pointerId = null)
    {
        if (!isDragging || (pointerId.HasValue && pointerId.Value != dragPointerId)) return;
        isDragging = false;
        if (tabCanvases[currentTab] == null) return;
        if (panelWindowRoutine != null) StopCoroutine(panelWindowRoutine);
        panelWindowRoutine = null;
        dragNeighbor = -1;
        for (int index = 0; index < tabCanvases.Length; index++) LeanTween.cancel(GetPanel(index));
        ShowTabs(currentTab);
        UpdatePanelsPosition(0);
    }

    private void OnDisable() => CancelDrag();
    public void OnCancel(BaseEventData eventData) => CancelDrag();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelDrag(); }
    private void OnApplicationPause(bool paused) { if (paused) CancelDrag(); }

    private void UpdateHeader()
    {
        if (gameHeader == null) return;
        bool hide = currentTab == 3 || currentTab == 4 ||
            (mainMenuButtons != null && mainMenuButtons.dorhamiPanel != null &&
             mainMenuButtons.dorhamiPanel.gameObject.activeInHierarchy);
        if (hide == headerHidden) return;
        headerHidden = hide;
        if (headerTween >= 0) LeanTween.cancel(headerTween);
        // Move the lowest edge above its parent's upper edge, including safe-area offsets.
        var parent = (RectTransform)gameHeader.parent;
        var corners = new Vector3[4];
        gameHeader.GetWorldCorners(corners);
        float bottom = parent.InverseTransformPoint(corners[0]).y;
        float distance = Mathf.Max(0, parent.rect.yMax - bottom) + 32;
        float target = hide ? gameHeader.anchoredPosition.y + distance : headerHome.y;
        headerTween = LeanTween.value(gameHeader.gameObject, gameHeader.anchoredPosition.y, target, headerSlideDuration)
            .setOnUpdate((float y) => gameHeader.anchoredPosition = new Vector2(headerHome.x, y))
            .setEase(LeanTweenType.easeOutQuad).setIgnoreTimeScale(true).id;
    }

    private void OnDestroy()
    {
        if (headerTween >= 0) LeanTween.cancel(headerTween);
    }

    private void HideFooter()
    {
        if (footerContainer == null) return;
        isFooterVisible = false;
        FooterVisibilityChanged?.Invoke();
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
        FooterVisibilityChanged?.Invoke();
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

    private void UpdatePanelsPosition(float offset)
    {
        shopPanel.anchoredPosition = new Vector2((0 - currentTab) * screenWidth + offset, 0);
        homePanel.anchoredPosition = new Vector2((2 - currentTab) * screenWidth + offset, 0);
        clanPanel.anchoredPosition = new Vector2((4 - currentTab) * screenWidth + offset, 0);
        socialPanel.anchoredPosition = new Vector2((3 - currentTab) * screenWidth + offset, 0);
        cosmeticsPanel.anchoredPosition = new Vector2((1 - currentTab) * screenWidth + offset, 0);
    }

    private RectTransform GetPanel(int index)
    {
        switch (index)
        {
            case 0: return shopPanel;
            case 1: return cosmeticsPanel;
            case 2: return homePanel;
            case 3: return socialPanel;
            default: return clanPanel;
        }
    }

    private void ShowTabs(int selected, int other = -1)
    {
        // Keep initialized pages alive. Re-enabling a whole hierarchy runs its setup again.
        for (int index = 0; index < tabCanvases.Length; index++)
        {
            bool visible = index == selected || index == other;
            tabCanvases[index].enabled = visible;
            tabRaycasters[index].enabled = index == selected;
            if (visible && !tabCanvases[index].gameObject.activeSelf)
                tabCanvases[index].gameObject.SetActive(true);
        }
    }

    private void SnapToTab(int tabIndex, int previousTab = -1)
    {
        if (previousTab < 0) previousTab = tabIndex;
        if (panelWindowRoutine != null) StopCoroutine(panelWindowRoutine);
        int other = tabIndex == previousTab ? dragNeighbor : previousTab;
        dragNeighbor = -1;
        ShowTabs(tabIndex, other);
        // A direct jump to a distant tab slides one screen without loading intermediate pages.
        if (Mathf.Abs(tabIndex - previousTab) > 1)
            GetPanel(tabIndex).anchoredPosition = new Vector2(Mathf.Sign(tabIndex - previousTab) * screenWidth, 0);
        for (int index = 0; index < 5; index++)
        {
            RectTransform panel = GetPanel(index);
            LeanTween.cancel(panel);
            if (index != tabIndex && index != other) continue;
            float targetX = Mathf.Clamp(index - tabIndex, -1, 1) * screenWidth;
            LeanTween.moveX(panel, targetX, slideDuration).setEase(LeanTweenType.easeOutQuint);
        }
        panelWindowRoutine = StartCoroutine(FinishPanelWindow(tabIndex));
    }

    private System.Collections.IEnumerator FinishPanelWindow(int tabIndex)
    {
        yield return new WaitForSeconds(slideDuration);
        if (currentTab == tabIndex)
        {
            ShowTabs(tabIndex);
            UpdatePanelsPosition(0);
        }
        panelWindowRoutine = null;
    }

    private void TriggerAnimators(int oldIndex, int newIndex)
    {
        Animator oldAnim = GetAnimator(oldIndex);
        Animator newAnim = GetAnimator(newIndex);

        if (oldAnim) { oldAnim.enabled = true; oldAnim.SetTrigger("Reverse"); }
        if (newAnim) { newAnim.enabled = true; newAnim.SetTrigger("Forward"); }

        UpdateBackground(oldIndex, false, true);
        UpdateBackground(newIndex, true, true);
    }

    private FooterBackground GetBackground(int index)
    {
        switch (index)
        {
            case 0: return shopBackground;
            case 1: return cosmeticsBackground;
            case 2: return homeBackground;
            case 3: return socialBackground;
            case 4: return clanBackground;
            default: return null;
        }
    }

    private readonly Dictionary<RectTransform, Vector2> backgroundOrigins = new Dictionary<RectTransform, Vector2>();

    private void UpdateBackground(int index, bool selected, bool animate)
    {
        FooterBackground background = GetBackground(index);
        if (background == null) return;

        if (animate && background.animator)
        {
            background.animator.enabled = true;
            background.animator.SetTrigger(selected ? "Forward" : "Reverse");
        }

        if (background.animator == null && background.image != null)
        {
            var rect = background.image.rectTransform;
            if (!backgroundOrigins.TryGetValue(rect, out var origin))
                backgroundOrigins[rect] = origin = rect.anchoredPosition;
            LeanTween.cancel(rect);
            float targetY = origin.y + (selected ? 20f : 0f);
            if (animate) LeanTween.moveY(rect, targetY, slideDuration).setEase(LeanTweenType.easeOutQuad);
            else rect.anchoredPosition = new Vector2(origin.x, targetY);
        }
        Sprite sprite = selected ? selectedBackgroundSprite : defaultBackgroundSprite;
        if (background.image && sprite)
            background.image.sprite = sprite;
    }

    Animator GetAnimator(int index)
    {
        return index == 0 ? shopAnimator : index == 1 ? cosmeticsAnimator : index == 2 ? homeAnimator : index == 3 ? socialAnimator : clanAnimator;
    }

    public void OnShopClicked() => OpenTab(0);
    public void OnCosmeticsClicked() => OpenTab(1);
    public void OnHomeClicked() => OpenTab(2);
    public void OnSocialClicked() => OpenTab(3);
    public void OnClanClicked() => OpenTab(4);

    private void OpenTab(int tabIndex)
    {
        if (IsFullScreenVoiceOpen || IsPalaceUpgradeRequired) return;
        CancelDrag();
        CloseAutoClosePanels();
        if (mainMenuButtons != null) mainMenuButtons.CloseAllSubPanels();

        if (currentTab == tabIndex) return;

        int previousTab = currentTab;
        TriggerAnimators(previousTab, tabIndex);
        currentTab = tabIndex;
        SnapToTab(currentTab, previousTab);

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlaySound("Swipe");
        TabChanged?.Invoke();
    }

    private bool IsAnyBlockingPanelActive()
    {
        if (IsFullScreenVoiceOpen) return true;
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

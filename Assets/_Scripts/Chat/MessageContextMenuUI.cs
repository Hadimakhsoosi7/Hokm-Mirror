using System;
using System.Collections.Generic;
using Hokm.Clans;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MessageContextMenuUI : MonoBehaviour
{
    private static MessageContextMenuUI instance;
    public static MessageContextMenuUI Instance
    {
        get
        {
            if (instance == null)
                instance = FindFirstObjectByType<MessageContextMenuUI>(FindObjectsInactive.Include);
            return instance;
        }
    }

    [Header("UI References")]
    [SerializeField] private GameObject popupPanel; // کل پنل پاپ‌آپ (شامل بک‌گراند و منو)
    [SerializeField] private Button closeBackgroundButton;

    // ---> این خط جدید اضافه شد <---
    [SerializeField] private RectTransform menuWindow; // این فقط همون پنجره کوچیکِ حاوی دکمه‌هاست

    [Header("Popup Elements")]
    [SerializeField] private TextMeshProUGUI usernameTitleText;
    [SerializeField] private Button viewProfileButton;
    [SerializeField] private Button reportButton;

    private TetraServer.ChatRoom.Message currentMessage;

    public bool IsOpen => popupPanel != null && popupPanel.activeInHierarchy;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        popupPanel.SetActive(false);
        if (menuWindow == null)
        {
            var panel = popupPanel.transform.Find("Panel");
            if (panel != null) menuWindow = panel as RectTransform;
        }

        if (closeBackgroundButton != null) closeBackgroundButton.onClick.AddListener(CloseMenu);
        if (viewProfileButton != null) viewProfileButton.onClick.AddListener(OnViewProfileClicked);
        if (reportButton != null) reportButton.onClick.AddListener(OnReportClicked);
    }

    // ---> ورودی دوم (targetRect) اضافه شد <---
    public void OpenMenu(TetraServer.ChatRoom.Message msg, RectTransform targetRect)
    {
        if (msg == null || msg.User == null) return;

        currentMessage = msg;
        OpenActions(msg.User.Nickname ?? "کاربر ناشناس", new[]
        {
            new ClanListItemView.ItemAction { Label = "نمایش پروفایل", Enabled = true,
                Invoke = () => { if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.OpenProfileFromNetwork(msg.User.AccountId); } },
            new ClanListItemView.ItemAction { Label = "گزارش تخلف", Enabled = true,
                Invoke = () => ShowReportPopup(msg) }
        }, targetRect);
    }

    public void OpenActions(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform targetRect)
    {
        // Snapshot actions: the source list may change while we wait for the keyboard.
        var list = new List<ClanListItemView.ItemAction>(actions);
        bool keyboardOpen = HideKeyboard();
        if (openRoutine != null) StopCoroutine(openRoutine);
        openRoutine = null;
        if (keyboardOpen && isActiveAndEnabled)
            openRoutine = StartCoroutine(OpenAfterKeyboard(title, list, targetRect));
        else
            ShowNow(title, list, targetRect);
    }

    // ---------------- Keyboard handling ----------------
    private static bool nativeKeyboardVisible;
    private Coroutine openRoutine;
    private RectTransform followTarget;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void TrackKeyboard()
    {
        UMI.MobileInput.OnKeyboardAction += (visible, _) => nativeKeyboardVisible = visible;
    }

    // Closes native keyboard + emoji panel. Returns true if something was open (layout will shift).
    private static bool HideKeyboard()
    {
        bool wasOpen = nativeKeyboardVisible || TouchScreenKeyboard.visible;
        foreach (var input in FindObjectsByType<UMI.MobileInputField>(FindObjectsSortMode.None))
        {
            if (input == null || !input.isActiveAndEnabled) continue;
            input.SetFocus(false);
        }
        var emoji = FindFirstObjectByType<ChatEmojiKeyboard>();
        if (emoji != null && emoji.IsOpen) wasOpen = true;
        ChatEmojiKeyboard.CloseActive();
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        return wasOpen;
    }

    private System.Collections.IEnumerator OpenAfterKeyboard(string title, List<ClanListItemView.ItemAction> actions, RectTransform target)
    {
        float start = Time.unscaledTime;
        // Wait for the OS keyboard to report hidden (with timeout for devices that never report).
        while ((nativeKeyboardVisible || TouchScreenKeyboard.visible) && Time.unscaledTime - start < 0.6f)
            yield return null;
        // Let chat/composer layouts react to the closed keyboard.
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(0.05f);
        openRoutine = null;
        ShowNow(title, actions, target);
    }

    private void LateUpdate()
    {
        // Keep the window on the message in case layout settles a frame later.
        if (followTarget != null && IsOpen) PlaceAtTarget(followTarget);
    }

    private void PlaceAtTarget(RectTransform target)
    {
        if (menuWindow == null || target == null || !target.gameObject.activeInHierarchy) return;
        var parent = menuWindow.parent as RectTransform;
        if (parent == null) return;

        Vector3 worldCenter = target.TransformPoint(target.rect.center);
        Vector2 center = parent.InverseTransformPoint(worldCenter);

        Vector2 size = Vector2.Scale(menuWindow.rect.size, menuWindow.localScale);
        Rect bounds = parent.rect;
        const float margin = 20f;
        float minX = bounds.xMin + size.x * 0.5f + margin, maxX = bounds.xMax - size.x * 0.5f - margin;
        float minY = bounds.yMin + size.y * 0.5f + margin, maxY = bounds.yMax - size.y * 0.5f - margin;
        center.x = minX <= maxX ? Mathf.Clamp(center.x, minX, maxX) : bounds.center.x;
        center.y = minY <= maxY ? Mathf.Clamp(center.y, minY, maxY) : bounds.center.y;

        Vector2 pivotOffset = Vector2.Scale(new Vector2(0.5f, 0.5f) - menuWindow.pivot, size);
        Vector2 pivotPos = center - pivotOffset;
        menuWindow.localPosition = new Vector3(pivotPos.x, pivotPos.y, menuWindow.localPosition.z);
    }

    private void ShowNow(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform targetRect)
    {
        var canvas = popupPanel.GetComponentInParent<Canvas>(true);
        if (canvas != null) popupPanel.transform.SetParent(canvas.rootCanvas.transform, true);
        usernameTitleText.text = title;
        ClanListItemView.ItemAction profile = null, report = null;
        foreach (var action in actions)
        {
            if (action.Label == "نمایش پروفایل") profile = action;
            else if (action.Label == "گزارش" || action.Label == "گزارش تخلف") report = action;
        }
        BindAction(viewProfileButton, profile);
        BindAction(reportButton, report);
        closeBackgroundButton.onClick.RemoveAllListeners();
        closeBackgroundButton.onClick.AddListener(CloseMenu);
        AutoPanelAnimator.OpenPopup(popupPanel);
        popupPanel.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        followTarget = targetRect;
        PlaceAtTarget(targetRect);
    }

    private void BindAction(Button button, ClanListItemView.ItemAction action)
    {
        button.gameObject.SetActive(true);
        button.interactable = action != null && action.Enabled;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => { CloseMenu(); action?.Invoke?.Invoke(); });
    }

    public void CloseMenu()
    {
        if (openRoutine != null) { StopCoroutine(openRoutine); openRoutine = null; }
        followTarget = null;
        AutoPanelAnimator.ClosePopup(popupPanel);
        currentMessage = null;
    }

    private void OnViewProfileClicked()
    {
        if (currentMessage == null || currentMessage.User == null) return;

        if (ProfilePanelUI.Instance != null)
        {
            string accountId = currentMessage.User.AccountId; // گرفتن آیدی کاربر فرستنده پیام

            // 🟢 فراخوانی متد جدید یکپارچه برای دریافت و نمایش پروفایل از سرور
            ProfilePanelUI.Instance.OpenProfileFromNetwork(accountId);
        }

        CloseMenu();
    }

    private void OnReportClicked()
    {
        if (currentMessage == null) return;
        var message = currentMessage;
        CloseMenu();
        ShowReportPopup(message);
    }

    // Asks for a reason first; the popup shows the result to the player.
    private static void ShowReportPopup(TetraServer.ChatRoom.Message message)
    {
        if (message == null) return;
        ReportReasonPopup.Show("گزارش پیام " + (message.User?.Nickname ?? ""), (reason, done) =>
        {
            if (ChatRoomManager.Instance == null) { done(false); return; }
            ChatRoomManager.Instance.ReportMessage(message, reason, () => done(true), () => done(false));
        });
    }
}
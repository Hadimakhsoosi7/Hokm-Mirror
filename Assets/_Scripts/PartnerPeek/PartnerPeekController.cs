using System.Collections.Generic;
using Hokm;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The eye button, its price popup and the peek itself. Nothing is created until the server
/// says the feature is open for this account, version and table.
/// </summary>
public sealed class PartnerPeekController : MonoBehaviour
{
    private static readonly Vector2 ButtonCenter = new Vector2(0.853f, 0.212f);
    // Relative to the settings button.
    private const float ButtonSize = 0.75f;
    private const float RetrySeconds = 10f;
    private const int MaxTriesPerHand = 3;
    private const float RequestTimeoutSeconds = 10f;

    private HokmUIManager ui;
    private HokmGameSession session;
    private GameObject settingsButton;
    private GameObject eyeButton;
    private GameObject paidBadge;
    private PartnerPeekEye eye;
    private GameObject popup;
    private TMP_Text popupMessage, popupCost;
    private Button confirmButton;
    private PartnerPeekArt art;
    private PartnerPeekHand hand;

    private PartnerPeekApi.State state;
    private int loadedHand = -1;
    private int loadTries;
    private float nextLoadAt;
    private float busyUntil;
    private int usedTrickId = -1;
    // A peek the server has not confirmed yet; sent again with the next call.
    private int unreportedTrickId = -1;
    private bool uiFailed;

    private bool IsBusy => Time.realtimeSinceStartup < busyUntil;
    private bool IsOpen => state != null && state.enabled;

    public static void Attach(HokmUIManager ui)
    {
        var controller = ui.gameObject.AddComponent<PartnerPeekController>();
        controller.ui = ui;
        controller.session = ui.session;
        controller.session.OnCardPlayed += controller.HandleCardPlayed;
    }

    private void OnDestroy()
    {
        if (session != null) session.OnCardPlayed -= HandleCardPlayed;
    }

    private void Update()
    {
        if (session == null || uiFailed) return;

        LoadStateWhenNeeded();
        if (!IsOpen && hand == null) return;

        bool canPeek = session.CanPeekPartnerNow && TetraServer.IsOnline;
        if (hand != null && hand.IsBusy)
        {
            if (session.IsCatchingUp || session.CurrentPhase != GamePhase.Playing) hand.HideNow();
            else if (!canPeek && session.CurrentTurnIndex >= 0) hand.CancelOffer();
        }

        bool available = canPeek && IsOpen && usedTrickId != session.PeekTrickId;
        if (!available && popup != null && popup.activeSelf) AutoPanelAnimator.ClosePopup(popup);
        ShowEyeButton(available && (hand == null || !hand.IsBusy));
        // A paid peek is still waiting.
        if (paidBadge != null && paidBadge.activeSelf != state.pending) paidBadge.SetActive(state.pending);
    }

    // Reads the server switch at the start of every hand, so turning it off reaches running matches.
    private void LoadStateWhenNeeded()
    {
        if (session.CurrentPhase != GamePhase.Playing || session.IsCatchingUp || !session.SupportsPartnerPeek) return;

        int handNumber = session.PeekTrickId / 100;
        if (handNumber != loadedHand)
        {
            loadedHand = handNumber;
            loadTries = 0;
            nextLoadAt = 0f;
        }
        if (loadTries >= MaxTriesPerHand || IsBusy || Time.realtimeSinceStartup < nextLoadAt) return;
        if (!TetraServer.IsOnline || session.PeekSessionId.Length == 0) return;

        loadTries++;
        nextLoadAt = Time.realtimeSinceStartup + RetrySeconds;
        int requestedHand = handNumber;
        if (unreportedTrickId >= 0) ReportUse();
        else PartnerPeekApi.GetState(session, reply =>
        {
            if (this == null || reply == null) return;
            // A payment sent meanwhile has the newer state.
            if (!IsBusy) Apply(reply);
            if (requestedHand == loadedHand) loadTries = MaxTriesPerHand;
        });
    }

    private void Apply(PartnerPeekApi.State reply)
    {
        if (!reply.HasState) return;
        state = reply;
        if (unreportedTrickId >= 0) state.pending = false;
        usedTrickId = Mathf.Max(usedTrickId, reply.lastTrickId);
    }

    private void HandleEyeClicked()
    {
        if (IsBusy || !IsOpen || !session.CanPeekPartnerNow) return;
        eye.Wink();
        // Paid earlier, but the player's turn came before a card was chosen.
        if (state.pending) { StartOffer(); return; }

        UpdatePopup();
        confirmButton.interactable = true;
        AutoPanelAnimator.OpenPopup(popup);
    }

    private void HandleConfirmClicked()
    {
        if (IsBusy || !IsOpen || !session.CanPeekPartnerNow) return;
        if (CurrencyManager.Cash < state.cost)
        {
            ui.ShowToastMessage("اسکناس کافی نداری!");
            return;
        }

        confirmButton.interactable = false;
        busyUntil = Time.realtimeSinceStartup + RequestTimeoutSeconds;
        int reported = unreportedTrickId;
        PartnerPeekApi.Pay(session, session.PeekTrickId, state.cost, reported, reply =>
        {
            if (this == null) return;
            busyUntil = 0f;
            confirmButton.interactable = true;
            if (reply == null)
            {
                ui.ShowToastMessage("ارتباط با سرور برقرار نشد. دوباره امتحان کن.");
                return;
            }
            if (reported >= 0 && reported == unreportedTrickId && reply.HasState) unreportedTrickId = -1;
            Apply(reply);

            if (reply.status == "PriceChanged")
            {
                UpdatePopup();
                return;
            }

            AutoPanelAnimator.ClosePopup(popup);
            if (reply.status != "Success")
            {
                if (reply.status == "Disabled" || reply.status == "LimitReached") state.enabled = false;
                if (!string.IsNullOrEmpty(reply.error)) ui.ShowToastMessage(reply.error);
                return;
            }

            TetraServer.CheckSyncClientFlexData(() =>
            {
                if (CurrencyManager.IsInitialized) CurrencyManager.Refresh();
            });
            if (session.CanPeekPartnerNow) StartOffer();
            else ui.ShowToastMessage("نوبتت شد! دفعهٔ بعد بدون پرداخت کارت رو ببین.");
        });
    }

    private void StartOffer()
    {
        if (!hand.Offer(session.PartnerIndex, state.revealSeconds)) return;
        ShowEyeButton(false);
        if (settingsButton != null) settingsButton.SetActive(false);
    }

    private void HandlePicked()
    {
        usedTrickId = unreportedTrickId = session.PeekTrickId;
        state.pending = false;
        ReportUse();
    }

    private void ReportUse()
    {
        int trickId = unreportedTrickId;
        PartnerPeekApi.Use(session, trickId, reply =>
        {
            if (this == null || reply == null || !reply.HasState || unreportedTrickId != trickId) return;
            unreportedTrickId = -1;
            if (!IsBusy) Apply(reply);
        });
    }

    private void HandleHandClosed()
    {
        if (settingsButton != null) settingsButton.SetActive(true);
    }

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        if (hand != null && playerIndex == session.PartnerIndex) hand.ReleaseCard(card);
    }

    #region UI

    private void ShowEyeButton(bool visible)
    {
        if (visible && eyeButton == null && !BuildUI()) return;
        if (eyeButton == null || eyeButton.activeSelf == visible) return;

        LeanTween.cancel(eyeButton);
        eyeButton.SetActive(visible);
        if (!visible) return;
        eyeButton.transform.localScale = Vector3.one * 0.6f;
        LeanTween.scale(eyeButton, Vector3.one, 0.22f).setEaseOutBack();
    }

    // Built from the scene's own settings button and give-up popup, so the look always matches.
    private bool BuildUI()
    {
        try
        {
            var settings = FindFirstObjectByType<SettingsMenuAnimator>();
            settingsButton = settings.SettingsButton.gameObject;
            art = Resources.Load<PartnerPeekArt>("PartnerPeek/PartnerPeekArt");
            BuildEyeButton();
            BuildPopup();
            hand = PartnerPeekHand.Create(ui);
            hand.Picked += HandlePicked;
            hand.Closed += HandleHandClosed;
            return true;
        }
        catch (System.Exception exception)
        {
            // The match must go on without the feature.
            uiFailed = true;
            if (eyeButton != null) eyeButton.SetActive(false);
            Debug.LogError("[PartnerPeek] Could not build the UI.");
            Debug.LogException(exception);
            return false;
        }
    }

    private void BuildEyeButton()
    {
        eyeButton = Instantiate(settingsButton, settingsButton.transform.parent);
        eyeButton.name = "PartnerPeekButton";
        eyeButton.SetActive(false);

        var rect = (RectTransform)eyeButton.transform;
        Vector2 half = (rect.anchorMax - rect.anchorMin) * (0.5f * ButtonSize);
        rect.anchorMin = ButtonCenter - half;
        rect.anchorMax = ButtonCenter + half;
        rect.anchoredPosition = Vector2.zero;

        var button = eyeButton.GetComponent<Button>();
        for (int i = eyeButton.transform.childCount - 1; i >= 0; i--)
            Destroy(eyeButton.transform.GetChild(i).gameObject);
        // The background stays as an invisible tap area.
        eyeButton.GetComponent<Image>().color = Color.clear;
        button.transition = Selectable.Transition.None;
        SetClick(button, HandleEyeClicked);
        eye = PartnerPeekEye.Create(eyeButton.transform, art);

        paidBadge = CreateImage("PaidBadge", eyeButton.transform, art.badge,
            new Vector2(0.74f, 0.66f), new Vector2(1.12f, 1.04f)).gameObject;
        paidBadge.SetActive(false);
    }

    private void BuildPopup()
    {
        GameObject source = ui.giveUpConfirmPanel;
        popup = Instantiate(source, source.transform.parent);
        popup.SetActive(false);
        popup.name = "PartnerPeekPopup";

        // The scene's green "cancel" button is the positive choice here.
        confirmButton = Find(ui.btnCancelGiveUp, source.transform);
        SetClick(confirmButton, HandleConfirmClicked);
        SetAnchors((RectTransform)confirmButton.transform, new Vector2(0.3f, 0.12f), new Vector2(0.7f, 0.36f));
        Find(ui.btnConfirmGiveUp, source.transform).gameObject.SetActive(false);

        foreach (TMP_Text text in popup.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.GetComponentInParent<Button>(true) != null) continue;
            popupMessage = text;
            break;
        }

        popupCost = Instantiate(popupMessage, popupMessage.transform.parent);
        popupCost.name = "CostText";
        SetAnchors(popupMessage.rectTransform, new Vector2(0.1f, 0.6f), new Vector2(0.88f, 0.9f));
        SetAnchors(popupCost.rectTransform, new Vector2(0.52f, 0.4f), new Vector2(0.75f, 0.58f));
        popupCost.alignment = TextAlignmentOptions.Left;

        Transform panel = popupMessage.transform.parent;
        CreateImage("CostIcon", panel, ui.cashSprite, new Vector2(0.34f, 0.39f), new Vector2(0.5f, 0.59f));

        // The sprite has a wide transparent border, so its rect is larger than the visible circle.
        Image close = CreateImage("CloseBTN", panel, art.close, new Vector2(0.835f, 0.745f), new Vector2(1.075f, 1.115f));
        close.raycastTarget = true;
        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = close;
        SetClick(closeButton, () => AutoPanelAnimator.ClosePopup(popup));
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax)
    {
        var host = new GameObject(name, typeof(RectTransform), typeof(Image));
        host.layer = parent.gameObject.layer;
        host.transform.SetParent(parent, false);
        SetAnchors((RectTransform)host.transform, anchorMin, anchorMax);
        var image = host.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private void UpdatePopup()
    {
        SetText(popupMessage, state.message, "می‌خوای یکی از کارت‌های یارت رو ببینی؟");
        SetText(popupCost, state.cost.ToString(), "0");
        SetText(confirmButton.GetComponentInChildren<TMP_Text>(true), state.confirmText, "ببینم");
    }

    private static void SetText(TMP_Text target, string value, string fallback)
    {
        if (target != null) target.text = string.IsNullOrEmpty(value) ? fallback : value;
    }

    private static void SetClick(Button button, UnityEngine.Events.UnityAction action)
    {
        // A new event also drops listeners saved in the scene.
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // Finds the copy of a source child by its position in the hierarchy.
    private Button Find(Button original, Transform sourceRoot)
    {
        var path = new Stack<int>();
        for (Transform node = original.transform; node != sourceRoot; node = node.parent)
            path.Push(node.GetSiblingIndex());
        Transform result = popup.transform;
        while (path.Count > 0) result = result.GetChild(path.Pop());
        return result.GetComponent<Button>();
    }

    #endregion
}

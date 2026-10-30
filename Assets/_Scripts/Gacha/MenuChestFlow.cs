using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Uses the existing menu panel and reward prefab; all grants remain server operations.</summary>
public sealed class MenuChestFlow : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text title, actionLabel, timerLabel;
    [SerializeField] private TMP_Text coinContentsLabel, cardContentsLabel;
    [SerializeField] private GameObject duplicateChestTitle;
    [SerializeField] private Image chestImage;
    [SerializeField] private RectTransform detailsArea;
    [SerializeField] private GameObject actionObject;
    [SerializeField] private Button closeButton;
    [SerializeField] private GameObject rewardPrefab;
    [SerializeField] private ChestPaymentConfirmationView paymentConfirmationPrefab;
    [SerializeField] private Sprite[] itemIcons;
    [SerializeField] private Sprite coinRewardIcon;
    [SerializeField] private Sprite cashIcon;
    private TMP_Text timerCaption;
    private TMP_Text priceLabel;
    private GameObject priceIcon, paymentDialog;
    private TMP_Text details;
    private Button action;
    private string chestId, chestType, errorMessage;
    private bool busy, confirming, recovering;
    private float nextTick;
    private GachaRewardView rewards;

    private void Awake()
    {
        action = actionObject.GetComponent<Button>() ?? actionObject.AddComponent<Button>();
        action.targetGraphic = actionObject.GetComponent<Image>();
        action.onClick = new Button.ButtonClickedEvent();
        action.onClick.AddListener(Act);
        closeButton.onClick = new Button.ButtonClickedEvent();
        closeButton.onClick.AddListener(Close);
        // Reuse the panel's text styling without its static localization binding.
        foreach (var component in title.GetComponents<MonoBehaviour>())
            if (component != title) component.enabled = false;
        foreach (var label in new[] { coinContentsLabel, cardContentsLabel })
            if (label)
                foreach (var component in label.GetComponents<MonoBehaviour>())
                    if (component != label) component.enabled = false;
        if (duplicateChestTitle) duplicateChestTitle.SetActive(false);
        BuildActionLayout();
        panel.SetActive(false);
    }

    private void OnEnable() { GachaService.StateChanged += StateChanged; GachaService.CatalogChanged += StateChanged; }
    private void OnDisable() { GachaService.StateChanged -= StateChanged; GachaService.CatalogChanged -= StateChanged; }

    private void StateChanged()
    {
        if (!GachaService.IsReady && !busy)
        {
            CancelPayment();
            panel.SetActive(false);
            if (rewards) Destroy(rewards.gameObject);
        }
        if (panel.activeSelf) Render();
    }

    public void Show(string id, Sprite icon)
    {
        if (busy || rewards) return;
        CancelPayment();
        chestId = id;
        errorMessage = null;
        confirming = false;
        recovering = GachaService.HasPendingOperation;
        chestImage.sprite = icon;
        chestImage.preserveAspect = true;
        AutoPanelAnimator.OpenPopup(panel);
        panel.transform.SetAsLastSibling();
        Render();
        GachaService.Refresh(_ => Render(), Error);
        if (GachaService.CatalogSnapshot == null) GachaService.LoadCatalog(_ => Render(), Error);
    }

    private JObject Chest()
    {
        var slots = GachaService.StateSnapshot?["Slots"] as JArray;
        return slots?.OfType<JObject>().FirstOrDefault(c => (string)c["ChestId"] == chestId);
    }

    private void Update()
    {
        if (panel.activeSelf && Time.unscaledTime >= nextTick)
        { nextTick = Time.unscaledTime + 1; Render(); }
        if (panel.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private int CashCost(JObject chest)
    {
        int unit = (int?)GachaService.CatalogSnapshot?["SpeedupMinutesPerCash"] ?? 0;
        if (unit <= 0) return -1;
        double remaining = ((long)chest["ReadyUtcTicks"] - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerMinute;
        return Math.Max(0, (int)Math.Ceiling(remaining / unit));
    }

    private JObject[] ActiveTimers()
    {
        return (GachaService.StateSnapshot?["Slots"] as JArray)?.OfType<JObject>()
            .Where(c => ((long?)c["ReadyUtcTicks"] ?? 0) > GachaService.EstimatedServerUtcTicks).ToArray() ?? new JObject[0];
    }

    private bool NeedsParallel() { return ActiveTimers().Any(c => !((bool?)c["IsParallelUnlock"] ?? false)); }

    private int ParallelCost()
    {
        var catalog = GachaService.CatalogSnapshot;
        if (!((bool?)catalog?["ParallelUnlockEnabled"] ?? false)) return 0;
        return (int?)(catalog?["Chests"] as JArray)?.OfType<JObject>()
            .FirstOrDefault(c => (string)c["Name"] == chestType)?["ParallelStartCashCost"] ?? 0;
    }

    private void Render()
    {
        if (!panel.activeSelf) return;
        SetPrice(-1);
        JObject chest = Chest();
        RenderContents(chest);
        closeButton.interactable = !busy;
        action.interactable = !busy && !GachaService.IsBusy && Tetra.TetraServer.IsOnline;
        if (chest == null)
        {
            action.interactable = recovering && !busy && !GachaService.IsBusy;
            title.text = "صندوق";
            details.text = errorMessage ?? "این صندوق دیگر در اسلات نیست.";
            actionLabel.text = recovering ? "بررسی درخواست قبلی" : "بستن";
            timerLabel.text = "";
            timerCaption.gameObject.SetActive(false);
            return;
        }
        chestType = (string)chest["ChestType"];
        title.text = Title(chestType);
        long ready = (long)chest["ReadyUtcTicks"];
        if (busy) { actionLabel.text = "در حال ارتباط…"; }
        else if (recovering) { actionLabel.text = "بررسی درخواست قبلی"; }
        else if (ready == 0)
        {
            bool needsParallel = NeedsParallel();
            int cost = ParallelCost();
            bool available = ActiveTimers().Length < 2 && cost > 0;
            action.interactable &= !needsParallel || available;
            if (!needsParallel)
            {
                actionLabel.text = "شروع بازشدن";

            }
            else if (available)
            {
                actionLabel.text = "هم‌زمان باز کن";
                SetPrice(cost);


            }
            else
            {
                actionLabel.text = "منتظر پایان تایمر بمان";

            }
        }
        else if (ready <= GachaService.EstimatedServerUtcTicks) { actionLabel.text = "بازش کن!"; }
        else
        {
            int cost = CashCost(chest);
            action.interactable &= cost >= 0;
            actionLabel.text = cost < 0 ? "در حال دریافت قیمت…" : "فوری باز کن";
            SetPrice(cost);
        }
        long seconds = ready == 0 ? (long)(int)chest["UnlockMinutes"] * 60
            : Math.Max(0, (long)Math.Ceiling((ready - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerSecond));
        bool readyToOpen = ready > 0 && seconds == 0;
        timerCaption.gameObject.SetActive(!readyToOpen);
        timerCaption.text = ready == 0 ? "زمان بازشدن" : "زمان باقی‌مانده";
        Place(timerLabel.rectTransform, new Vector2(.03f, .12f), new Vector2(.57f, readyToOpen ? .88f : .58f));
        timerLabel.text = ready > 0 && seconds == 0 ? "آماده!" : $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
        details.text = errorMessage ?? "";
    }

    private void RenderContents(JObject chest)
    {
        // The server freezes this row using the player's trophies when the chest is earned.
        // It is the same row used to roll rewards, including the first-chest card allocation.
        var row = chest?["RewardRow"] as JObject;
        if (coinContentsLabel)
            coinContentsLabel.text = row?["maxCoin"] != null ? $"تا سقف {row["maxCoin"]} سکه" : "—";
        if (cardContentsLabel)
            cardContentsLabel.text = row?["totalCards"] != null ? $"{row["totalCards"]} کارت" : "—";
        if (duplicateChestTitle) duplicateChestTitle.SetActive(false);
    }

    private void Act()
    {
        if (busy || confirming || GachaService.IsBusy) return;
        if (GachaService.HasPendingOperation)
        {
            recovering = true;
            Run((success, failure) => GachaService.RetryPending(success, failure));
            return;
        }
        var chest = Chest();
        if (chest == null) { Close(); return; }
        long ready = (long)chest["ReadyUtcTicks"];
        if (ready == 0)
        {
            if (!NeedsParallel()) { Run((success, failure) => GachaService.StartChest(chestId, success, failure)); return; }
            int parallelCost = ParallelCost();
            if (parallelCost <= 0 || ActiveTimers().Length >= 2) return;
            if (parallelCost > CurrencyManager.Cash) { Error("InsufficientCash"); return; }
            ShowPayment(parallelCost, true); return;
        }
        if (ready <= GachaService.EstimatedServerUtcTicks)
        { Run((success, failure) => GachaService.OpenChest(chestId, success, failure)); return; }
        int cost = CashCost(chest);
        if (cost < 0) return;
        if (cost > CurrencyManager.Cash) { Error("InsufficientCash"); return; }
        ShowPayment(cost, false);
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private TMP_Text Label(string name, Transform parent, string text, Vector2 min, Vector2 max)
    {
        var label = Instantiate(actionLabel, parent);
        label.name = name;
        label.text = text;
        label.raycastTarget = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 22; label.fontSizeMax = 48;
        label.alignment = TextAlignmentOptions.Center;
        Place(label.rectTransform, min, max);
        return label;
    }

    private Image CashImage(Transform parent, Vector2 min, Vector2 max)
    {
        var go = new GameObject("CashIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false); go.layer = panel.layer;
        var image = go.GetComponent<Image>(); image.sprite = cashIcon;
        image.preserveAspect = true; image.raycastTarget = false;
        Place((RectTransform)go.transform, min, max);
        return image;
    }

    private void BuildActionLayout()
    {
        var rect = (RectTransform)actionObject.transform;
        Transform parent = rect.parent;
        var bar = new GameObject("ChestUnlockBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        bar.layer = panel.layer; bar.transform.SetParent(parent, false);
        var barRect = (RectTransform)bar.transform;
        barRect.anchorMin = barRect.anchorMax = new Vector2(.5f,.5f);
        barRect.sizeDelta = new Vector2(860, 200);
        barRect.anchoredPosition = new Vector2(0,-205);
        bar.GetComponent<Image>().color = new Color(.12f,.29f,.13f,.96f);
        bar.GetComponent<Image>().raycastTarget = false;
        var outline = bar.GetComponent<Outline>();
        outline.effectColor = new Color(.85f,.68f,.25f,1);
        outline.effectDistance = new Vector2(2,-2);
        timerLabel.transform.SetParent(bar.transform, false);
        Place(timerLabel.rectTransform, new Vector2(.03f,.12f), new Vector2(.57f,.58f));
        timerLabel.enableAutoSizing = true;
        timerLabel.fontSizeMin = 42; timerLabel.fontSizeMax = 56;
        timerLabel.alignment = TextAlignmentOptions.Center;
        timerLabel.raycastTarget = false;
        timerCaption = Label("UnlockTimeCaption", bar.transform, "زمان بازشدن", new Vector2(.03f,.6f), new Vector2(.57f,.92f));
        timerCaption.fontSizeMin = 32; timerCaption.fontSizeMax = 42;
        rect.SetParent(bar.transform, false);
        Place(rect, new Vector2(.60f,.07f), new Vector2(.985f,.93f));
        details = Label("ChestStatus", parent, "", Vector2.zero, Vector2.one);
        details.rectTransform.anchorMin = details.rectTransform.anchorMax = new Vector2(.5f, .5f);
        details.rectTransform.sizeDelta = new Vector2(720, 50);
        details.rectTransform.anchoredPosition = new Vector2(0, -70);
        details.fontSizeMax = 36;
        priceLabel = Label("CashPrice", rect, "", new Vector2(.32f,.06f), new Vector2(.53f,.46f));
        priceIcon = CashImage(rect, new Vector2(.54f,.09f), new Vector2(.72f,.43f)).gameObject;
        priceLabel.fontSizeMin = 46; priceLabel.fontSizeMax = 58;
        SetPrice(-1);
    }

    private void SetPrice(int cost)
    {
        bool paid = cost >= 0;
        priceLabel.gameObject.SetActive(paid); priceIcon.SetActive(paid);
        priceLabel.text = paid ? cost.ToString() : "";
        Place(actionLabel.rectTransform, new Vector2(.06f, paid ? .46f : .12f), new Vector2(.94f,.92f));
        actionLabel.enableAutoSizing = true;
        actionLabel.fontSizeMin = 32; actionLabel.fontSizeMax = 46;
    }

    private void CancelPayment()
    {
        confirming = false;
        if (paymentDialog) Destroy(paymentDialog);
        paymentDialog = null;
    }

    private void ShowPayment(int cost, bool parallel)
    {
        if (!paymentConfirmationPrefab) { Error("MissingPaymentConfirmationPrefab"); return; }
        confirming = true;
        var view = Instantiate(paymentConfirmationPrefab, panel.transform, false);
        paymentDialog = view.gameObject;
        paymentDialog.name = "ChestPaymentConfirmation";
        Place((RectTransform)paymentDialog.transform, Vector2.zero, Vector2.one);
        paymentDialog.transform.SetAsLastSibling();
        view.Configure(cost, parallel, () =>
        {
            CancelPayment();
            if (parallel) Run((ok, fail) => GachaService.StartParallelChest(chestId, cost, ok, fail));
            else Run((ok, fail) => GachaService.SpeedupChest(chestId, ok, fail, cost));
        }, CancelPayment);
    }

    private void Run(Action<Action<JObject>, Action<string>> request)
    {
        busy = true;
        errorMessage = null;
        Render();
        request(receipt =>
        {
            busy = false; confirming = false; recovering = false;
            JObject result = receipt["Result"] as JObject ?? receipt;
            JObject reward = result["Reward"] as JObject;
            if (reward != null)
            {
                panel.SetActive(false);
                var instance = Instantiate(rewardPrefab, panel.transform.parent);
                instance.SetActive(false);
                rewards = instance.AddComponent<GachaRewardView>();
                rewards.Configure(reward, (string)result["ChestType"] ?? chestType, itemIcons, coinRewardIcon);
                instance.SetActive(true);
                instance.transform.SetAsLastSibling();
            }
            else Render();
        }, Error);
    }

    private void Error(string code)
    {
        busy = false;
        confirming = false;
        recovering = GachaService.HasPendingOperation;
        switch (code)
        {
            case "ParallelLimitReached": errorMessage = "دو تایمر فعال داری؛ منتظر پایان یکی بمان."; break;
            case "ParallelNotNeeded": errorMessage = "تایمر عادی آزاد شد؛ شروع رایگان را بزن."; break;
            case "ParallelUnavailable": errorMessage = "شروع هم‌زمان برای این صندوق فعال نیست."; break;
            case "AnotherChestUnlocking": errorMessage = "یک صندوق دیگر در حال بازشدن است."; break;
            case "InsufficientCash":
                errorMessage = "اسکناس کافی نداری.";
                if (NotEnoughCurrencyManager.Instance != null)
                {
                    var chest = Chest();
                    int requiredCash = chest != null && ((long?)chest["ReadyUtcTicks"] ?? 0) > 0
                        ? CashCost(chest) : ParallelCost();
                    panel.SetActive(false);
                    NotEnoughCurrencyManager.Instance.HandleCashShortage(
                        Math.Max(1, requiredCash), () => panel.SetActive(false), true);
                }
                break;
            case "PriceChanged": errorMessage = "قیمت تغییر کرده؛ دوباره بررسی کن."; break;
            case "StaleRevision": errorMessage = "وضعیت به‌روز شد؛ دوباره امتحان کن."; break;
            case "GachaOffline": case "GachaTimeout": case "GachaTransportError":
                errorMessage = "ارتباط قطع شد؛ برای بررسی همان درخواست دوباره بزن."; break;
            default: errorMessage = "درخواست انجام نشد: " + code; break;
        }
        Render();
    }

    private void Close() { if (!busy) { if (confirming) { CancelPayment(); return; } AutoPanelAnimator.ClosePopup(panel); } }
    public static string Title(string type)
    {
        switch (type)
        {
            case "Wooden": return "صندوق چوبی";
            case "Silver": return "صندوق نقره‌ای";
            case "Golden": return "صندوق طلایی";
            case "Magical": return "صندوق جادویی";
            default: return "صندوق";
        }
    }
}

using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Drives ChestInfoAndOpenPanel and the chest reward prefab; all grants remain server operations.</summary>
public sealed class MenuChestFlow : MonoBehaviour
{
    [Header("ChestInfoAndOpenPanel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text title, actionLabel, timerLabel;
    [SerializeField] private TMP_Text coinContentsLabel, cardContentsLabel;
    [Tooltip("Optional line for errors/status.")]
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private Image chestImage;
    [SerializeField] private Button actionButton, closeButton;

    [Header("Reward")]
    [SerializeField] private GachaRewardView rewardPrefab;
    [SerializeField] private ChestPaymentConfirmationView paymentConfirmationPrefab;
    [Tooltip("Card icon per server ItemId (index = ItemId - 1).")]
    [SerializeField] private Sprite[] itemIcons;
    [SerializeField] private Sprite coinRewardIcon;
    [SerializeField] private PalaceCardsManagerVFX palaceCardsVfx;

    private GameObject paymentDialog;
    private string chestId, chestType, errorMessage;
    private bool busy, confirming, recovering;
    private float nextTick;
    private GachaRewardView rewards;
    internal bool IsShowingChestUI => busy || rewards || (panel && panel.activeInHierarchy);
    internal RectTransform TutorialRewardTarget => rewards ? rewards.TutorialTarget : null;

    private void Awake()
    {
        if (!panel || !title || !actionLabel || !timerLabel || !chestImage || !actionButton || !closeButton)
        {
            Debug.LogError("[Gacha] MenuChestFlow has unassigned references. Run Tools > Gacha > Setup Menu Scene.", this);
            enabled = false;
            return;
        }
        actionButton.onClick = new Button.ButtonClickedEvent();
        actionButton.onClick.AddListener(Act);
        closeButton.onClick = new Button.ButtonClickedEvent();
        closeButton.onClick.AddListener(Close);
        GachaText.DetachLocalization(title, actionLabel, timerLabel, coinContentsLabel, cardContentsLabel, statusLabel);
        SetStatus("");
        panel.SetActive(false);
    }

    private void SetStatus(string text) { if (statusLabel) statusLabel.text = text; }

    /// <summary>A ready chest opens immediately, without the info popup. Errors fall back to the popup.</summary>
    public void OpenReady(string id, Sprite icon)
    {
        if (!enabled || busy || rewards || GachaService.IsBusy) return;
        if (GachaService.HasPendingOperation) { Show(id, icon); return; }
        CancelPayment();
        chestId = id; errorMessage = null; recovering = false;
        chestImage.sprite = icon; chestImage.preserveAspect = true;
        Run((success, failure) => GachaService.OpenChest(chestId, success, failure));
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
        if (!enabled || busy || rewards) return;
        CancelPayment();
        chestId = id;
        errorMessage = null;
        confirming = false;
        recovering = GachaService.HasPendingOperation;
        chestImage.sprite = icon;
        chestImage.preserveAspect = true;
        AutoPanelAnimator.OpenPopup(panel, suspendInputs: true);
        AnalyticsManager.Track("chest_view", new { schema_v = 2, origin = "menu" });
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

    private static string Clock(long seconds) { return $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}"; }
    private static string WithCash(string label, int cost) { return cost >= 0 ? $"{label} ({cost} اسکناس)" : label; }

    private void Render()
    {
        if (!panel.activeSelf) return;
        JObject chest = Chest();
        RenderContents(chest);
        closeButton.interactable = !busy;
        actionButton.interactable = !busy && !GachaService.IsBusy && Tetra.TetraServer.IsOnline;
        SetStatus(errorMessage ?? "");
        if (chest == null)
        {
            actionButton.interactable = recovering && !busy && !GachaService.IsBusy;
            title.text = "صندوق";
            if (errorMessage == null) SetStatus("این صندوق دیگر در اسلات نیست.");
            actionLabel.text = recovering ? "بررسی درخواست قبلی" : "بستن";
            timerLabel.text = "";
            return;
        }
        chestType = (string)chest["ChestType"];
        title.text = Title(chestType);
        long ready = (long)chest["ReadyUtcTicks"];
        long seconds = ready == 0 ? (long)(int)chest["UnlockMinutes"] * 60
            : Math.Max(0, (long)Math.Ceiling((ready - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerSecond));
        timerLabel.text = ready > 0 && seconds == 0 ? "آماده!" : Clock(seconds);

        if (busy) { actionLabel.text = "در حال ارتباط…"; }
        else if (recovering) { actionLabel.text = "بررسی درخواست قبلی"; }
        else if (ready == 0)
        {
            bool needsParallel = NeedsParallel();
            int cost = ParallelCost();
            bool available = ActiveTimers().Length < 2 && cost > 0;
            actionButton.interactable &= !needsParallel || available;
            actionLabel.text = !needsParallel ? "شروع بازشدن"
                : available ? WithCash("هم‌زمان باز کن", cost)
                : "منتظر پایان تایمر بمان";
        }
        else if (ready <= GachaService.EstimatedServerUtcTicks) { actionLabel.text = "بازش کن!"; }
        else
        {
            int cost = CashCost(chest);
            actionButton.interactable &= cost >= 0;
            actionLabel.text = cost < 0 ? "در حال دریافت قیمت…" : WithCash("فوری باز کن", cost);
        }
    }

    private void RenderContents(JObject chest)
    {
        // The server freezes this row using the account level when the chest is earned.
        var row = chest?["RewardRow"] as JObject;
        if (coinContentsLabel)
            coinContentsLabel.text = row?["maxCoin"] != null ? $"تا سقف {row["maxCoin"]} سکه" : "—";
        if (cardContentsLabel)
            cardContentsLabel.text = row?["totalCards"] != null ? $"{row["totalCards"]} کارت" : "—";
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
            if (reward != null && rewardPrefab)
            {
                ShowChestReward(reward, (string)result["ChestType"] ?? chestType, result["PalaceTutorial"] as JObject);
                panel.SetActive(false);
            }
            else Render();
        }, Error);
    }

    public void ShowPurchasedReward(JObject reward, string type) => ShowChestReward(reward, type);

    private void ShowChestReward(JObject reward, string type, JObject tutorial = null)
    {
        if (!rewardPrefab || reward == null) return;
        if (rewards) Destroy(rewards.gameObject);
        rewards = ShowReward(reward, type, panel.transform.parent,
            openImmediately: tutorial != null, useRarityCardArt: true, tutorial: tutorial);
    }

    internal void ShowGoldenPathReward(JObject contents, string type, Transform parent)
    {
        if (!rewardPrefab || contents == null || !parent) return;
        ShowReward(contents, type, parent, openImmediately: true, useRarityCardArt: false);
    }

    private GachaRewardView ShowReward(JObject reward, string type, Transform parent, bool openImmediately,
        bool useRarityCardArt, JObject tutorial = null)
    {
        var view = Instantiate(rewardPrefab, parent);
        var instance = view.gameObject;
        instance.name = "ChestReward";
        instance.SetActive(false);
        view.Configure(reward, type, itemIcons, coinRewardIcon, openImmediately, useRarityCardArt, palaceCardsVfx, tutorial);
        instance.SetActive(true);
        instance.transform.SetAsLastSibling();
        return view;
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
        // A direct open (OpenReady) failed: show the popup so the error and retry are visible.
        if (!panel.activeSelf && code != "InsufficientCash") { AutoPanelAnimator.OpenPopup(panel, suspendInputs: true); panel.transform.SetAsLastSibling(); }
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
            case "ShopGiant": return "صندوق غول‌آسا";
            case "ShopLegendary": return "صندوق افسانه‌ای";
            case "ShopRoyal": return "صندوق شاهانه";
            default: return "صندوق";
        }
    }
}

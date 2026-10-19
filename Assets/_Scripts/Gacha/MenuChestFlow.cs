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
    [SerializeField] private Image chestImage;
    [SerializeField] private RectTransform detailsArea;
    [SerializeField] private GameObject actionObject;
    [SerializeField] private Button closeButton;
    [SerializeField] private GameObject rewardPrefab;
    [SerializeField] private Sprite[] itemIcons;
    private TMP_Text details;
    private Button action;
    private string chestId, chestType, errorMessage;
    private bool busy, confirming, recovering;
    private int confirmedCost;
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
        details = Instantiate(timerLabel, detailsArea);
        details.name = "ChestContentsAndStatus";
        details.rectTransform.anchorMin = Vector2.zero;
        details.rectTransform.anchorMax = Vector2.one;
        details.rectTransform.offsetMin = new Vector2(24, 18);
        details.rectTransform.offsetMax = new Vector2(-24, -18);
        details.enableAutoSizing = true;
        details.fontSizeMin = 18;
        details.fontSizeMax = 36;
        details.raycastTarget = false;
        panel.SetActive(false);
    }

    private void OnEnable() { GachaService.StateChanged += StateChanged; }
    private void OnDisable() { GachaService.StateChanged -= StateChanged; }

    private void StateChanged()
    {
        if (!GachaService.IsReady && !busy)
        {
            panel.SetActive(false);
            if (rewards) Destroy(rewards.gameObject);
        }
        if (panel.activeSelf) Render();
    }

    public void Show(string id, Sprite icon)
    {
        if (busy || rewards) return;
        chestId = id;
        errorMessage = null;
        confirming = false;
        recovering = GachaService.HasPendingOperation;
        chestImage.sprite = icon;
        chestImage.preserveAspect = true;
        panel.SetActive(true);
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

    private void Render()
    {
        if (!panel.activeSelf) return;
        JObject chest = Chest();
        closeButton.interactable = !busy;
        action.interactable = !busy && !GachaService.IsBusy && Tetra.TetraServer.IsOnline;
        if (chest == null)
        {
            action.interactable = recovering && !busy && !GachaService.IsBusy;
            title.text = "صندوق";
            details.text = errorMessage ?? "این صندوق دیگر در اسلات نیست.";
            actionLabel.text = recovering ? "بررسی درخواست قبلی" : "بستن";
            timerLabel.text = "";
            return;
        }
        chestType = (string)chest["ChestType"];
        title.text = Title(chestType);
        var row = chest["RewardRow"];
        string contents = $"کارت: {row?["totalCards"]}\nسکه: {row?["minCoin"]} تا {row?["maxCoin"]}";
        foreach (var pair in new[] { new[] { "GuaranteedRareCards", "کمیاب" }, new[] { "GuaranteedEpicCards", "حماسی" }, new[] { "GuaranteedLegendaryCards", "افسانه‌ای" } })
            if ((int?)row?[pair[0]] > 0) contents += $"\nحداقل {row[pair[0]]} کارت {pair[1]}";
        long ready = (long)chest["ReadyUtcTicks"];
        if (busy) { actionLabel.text = "در حال ارتباط…"; }
        else if (recovering) { actionLabel.text = "بررسی درخواست قبلی"; }
        else if (ready == 0) { actionLabel.text = "شروع بازشدن"; }
        else if (ready <= GachaService.EstimatedServerUtcTicks) { actionLabel.text = "دریافت جایزه"; }
        else
        {
            int cost = CashCost(chest);
            action.interactable &= cost >= 0;
            actionLabel.text = confirming ? "تأیید پرداخت" : "بازکردن فوری";
            contents += cost >= 0 ? $"\nهزینهٔ فوری: {cost} اسکناس" : "\nدر حال دریافت قیمت…";
            if (confirming) contents += "\nبرای پرداخت دوباره دکمه را بزن.";
        }
        long seconds = ready == 0 ? (long)(int)chest["UnlockMinutes"] * 60
            : Math.Max(0, (long)Math.Ceiling((ready - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerSecond));
        timerLabel.text = ready > 0 && seconds == 0 ? "آماده" : $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
        details.text = contents + (string.IsNullOrEmpty(errorMessage) ? "" : "\n" + errorMessage);
    }

    private void Act()
    {
        if (busy || GachaService.IsBusy) return;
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
        { Run((success, failure) => GachaService.StartChest(chestId, success, failure)); return; }
        if (ready <= GachaService.EstimatedServerUtcTicks)
        { Run((success, failure) => GachaService.OpenChest(chestId, success, failure)); return; }
        int cost = CashCost(chest);
        if (cost < 0) return;
        if (!confirming || cost > confirmedCost)
        { confirming = true; confirmedCost = cost; Render(); return; }
        Run((success, failure) => GachaService.SpeedupChest(chestId, success, failure, confirmedCost));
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
                rewards.Configure(reward, (string)result["ChestType"] ?? chestType, itemIcons);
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
            case "AnotherChestUnlocking": errorMessage = "یک صندوق دیگر در حال بازشدن است."; break;
            case "InsufficientCash": errorMessage = "اسکناس کافی نداری."; break;
            case "PriceChanged": errorMessage = "قیمت تغییر کرده؛ دوباره بررسی کن."; break;
            case "StaleRevision": errorMessage = "وضعیت به‌روز شد؛ دوباره امتحان کن."; break;
            case "GachaOffline": case "GachaTimeout": case "GachaTransportError":
                errorMessage = "ارتباط قطع شد؛ برای بررسی همان درخواست دوباره بزن."; break;
            default: errorMessage = "درخواست انجام نشد: " + code; break;
        }
        Render();
    }

    private void Close() { if (!busy) { panel.SetActive(false); confirming = false; } }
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

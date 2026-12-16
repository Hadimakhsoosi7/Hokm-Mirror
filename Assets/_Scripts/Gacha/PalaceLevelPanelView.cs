using System;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PalaceLevelPanelView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text palaceLevel, playerLevel;
    [SerializeField] private TMP_Text playerProgressLabel;
    [SerializeField] private Slider playerSlider;
    [Tooltip("Optional separate ready-state button. When empty, Upgrade Locked handles both states.")]
    [SerializeField] private UnityEngine.UI.Button upgradeReady;
    [SerializeField] private UnityEngine.UI.Button upgradeLocked;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private TMP_Text readyLabel, lockedLabel;
    [SerializeField] private GameObject lockIcon;

    [Header("Palace Colors")]
    [SerializeField] private GameObject neededTrophy, colorChangePanel;
    [SerializeField] private Button[] colorButtons;
    [SerializeField] private GameObject[] colorChecks, colorUnlockLabels;
    [SerializeField] private Button changeColorButton;
    [SerializeField] private TMP_Text changeColorLabel, colorCostLabel;
    [SerializeField] private GameObject colorCoinIcon;

    internal event Action<int> ColorPreviewChanged, ColorChangeRequested, ColorRevealCanceled, ColorPurchased;

    private const int RoomId = PalaceInventoryView.RoomViewId;
    private static readonly string RoomKey = RoomId.ToString();
    private int upgradeStage;
    private RectTransform panelSurface;
    private Vector2 purchaseLabelAnchors;
    private Action<int> confirmUpgrade;
    private JObject colorOptions;
    private string selectedColor, previewColor;
    private bool closing, colorBusy;
    private long? purchasedColorRevision;
    private Button UpgradeButton => upgradeReady ? upgradeReady : upgradeLocked;
    internal bool RequiresUpgrade => upgradeStage > 0 && gameObject.activeInHierarchy;
    internal RectTransform TutorialTarget => RequiresUpgrade && UpgradeButton ? UpgradeButton.transform as RectTransform : null;
    internal string PreviewColor => isActiveAndEnabled && !closing ? previewColor : null;

    private void Awake()
    {
        // Layout, typography and decorative visibility are authored in the prefab.
        GachaText.DetachLocalization(readyLabel, lockedLabel, palaceLevel, playerLevel, playerProgressLabel,
            changeColorLabel, colorCostLabel);
        if (readyLabel) readyLabel.text = "ارتقا";
        if (playerSlider) playerSlider.interactable = false;
        if (upgradeReady) upgradeReady.interactable = false;
        if (upgradeLocked) upgradeLocked.interactable = false;
        if (UpgradeButton) UpgradeButton.onClick.AddListener(ConfirmUpgrade);
        if (closeButton) closeButton.onClick.AddListener(Close);

        if (changeColorButton) changeColorButton.onClick.AddListener(ApplyColor);
        if (changeColorLabel)
        {
            var labelRect = changeColorLabel.rectTransform;
            purchaseLabelAnchors = new Vector2(labelRect.anchorMin.x, labelRect.anchorMax.x);
        }
        if (colorButtons != null)
            for (int i = 0; i < colorButtons.Length; i++)
            {
                int slot = i;
                colorButtons[i].onClick.AddListener(() => SelectColor(slot));
            }
        if (colorUnlockLabels != null)
            foreach (var label in colorUnlockLabels) label.SetActive(false);

        panelSurface = (RectTransform)transform.Find("PanelBG");
    }

    private void OnDisable()
    {
        ClearPreview();
        CompleteColorPurchase();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && panelSurface &&
            !RectTransformUtility.RectangleContainsScreenPoint(panelSurface, eventData.position, eventData.pressEventCamera))
            Close();
    }

    internal void Open(JObject snapshot)
    {
        if (!(snapshot?["RoomProgress"] is JObject)) return;
        closing = false;
        AutoPanelAnimator.OpenPopup(gameObject);
        Render(snapshot);
    }

    internal void OpenUpgrade(JObject snapshot, int stage, Action<int> onConfirm)
    {
        if (!(snapshot?["RoomProgress"] is JObject)) return;
        bool wasRequired = RequiresUpgrade;
        upgradeStage = stage;
        confirmUpgrade = onConfirm;
        if (wasRequired) Render(snapshot);
        else
        {
            Open(snapshot);
            if (UpgradeButton) UpgradeButton.Select();
        }
    }

    internal void Close()
    {
        if (!RequiresUpgrade) Dismiss();
    }

    internal void Dismiss()
    {
        upgradeStage = 0;
        confirmUpgrade = null;
        closing = true;
        ClearPreview();
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private void ConfirmUpgrade()
    {
        if (!RequiresUpgrade) return;
        var confirm = confirmUpgrade;
        int stage = upgradeStage;
        Dismiss();
        confirm?.Invoke(stage);
    }

    internal void Render(JObject snapshot)
    {
        if (closing) return;
        if (!(snapshot?["RoomProgress"] is JObject room))
        {
            Dismiss();
            return;
        }

        int stage = (int?)room["Stage"] ?? 0;
        int trophy = (int?)room["Trophy"] ?? ProgressManager.Trophy;
        int? next = (int?)room["NextArenaTrophy"];
        int floor = (int?)room["CurrentArenaTrophy"] ?? 0;
        bool ready = RequiresUpgrade;
        bool showColors = colorChangePanel && stage > 0 && !ready && !next.HasValue;
        if (neededTrophy) neededTrophy.SetActive(!showColors);
        if (colorChangePanel) colorChangePanel.SetActive(showColors);
        ReadColorOptions(showColors ? snapshot["PalaceColors"]?[RoomKey] : null);

        if (palaceLevel) palaceLevel.text = $"سطح {stage}";
        if (playerLevel) playerLevel.text = trophy.ToString();
        if (playerProgressLabel) playerProgressLabel.text = next.HasValue ? $"{trophy}/{next.Value}" : $"{trophy} کاپ";
        if (playerSlider) playerSlider.normalizedValue = next.HasValue ? Mathf.InverseLerp(floor, next.Value, trophy) : 1f;
        if (lockIcon) lockIcon.SetActive(!ready && next.HasValue);
        if (lockedLabel)
            lockedLabel.text = ready && !upgradeReady ? "ارتقا" : next.HasValue ? $"ارتقا قصر در کاپ {next.Value}" : "بالاترین سطح قصر";
        if (upgradeReady)
        {
            upgradeReady.interactable = ready;
            upgradeReady.gameObject.SetActive(ready);
        }
        // Keep the locked button visible only while waiting for the next palace upgrade.
        if (upgradeLocked && upgradeLocked != upgradeReady)
        {
            upgradeLocked.interactable = !upgradeReady && ready;
            upgradeLocked.gameObject.SetActive(!showColors && (!upgradeReady || !ready));
        }
        if (closeButton) closeButton.gameObject.SetActive(!ready);
    }

    private void ReadColorOptions(JToken palette)
    {
        if (!colorChangePanel) return;
        colorOptions = new JObject();
        selectedColor = (string)palette?["Selected"];
        if (palette?["Options"] is JArray options)
            foreach (var option in options)
                colorOptions[(string)option["Id"]] = option.DeepClone();
        if (previewColor != null && colorOptions[previewColor] == null) ClearPreview();
        changeColorButton.gameObject.SetActive(colorChangePanel.activeSelf && colorOptions.Count > 0);
        RenderColors();
    }

    // The four discs are authored from red through cyan in this order.
    private static readonly string[] ColorIds = { "red", "green", "purple", "cyan" };

    private void SelectColor(int slot)
    {
        if (closing || colorBusy || GachaService.HasPendingOperation) return;
        string color = ColorIds[slot];
        if (colorOptions?[color] == null) return;
        previewColor = color == selectedColor ? null : color;
        RenderColors();
        ColorPreviewChanged?.Invoke(RoomId);
    }

    private void ClearPreview()
    {
        if (previewColor == null) return;
        previewColor = null;
        ColorPreviewChanged?.Invoke(RoomId);
    }

    private int? PreviewCost => previewColor == null ? null : (int?)colorOptions?[previewColor]?["CoinCost"];

    private void RenderColors()
    {
        for (int i = 0; i < colorButtons.Length; i++)
        {
            string color = ColorIds[i];
            colorButtons[i].interactable = !colorBusy && colorOptions[color] != null;
            colorChecks[i].SetActive(color == selectedColor);
            var outline = colorButtons[i].image;
            var tint = outline.color;
            tint.a = color == (previewColor ?? selectedColor) ? 1f : .45f;
            outline.color = tint;
        }

        int? cost = PreviewCost;
        bool retry = GachaService.HasPendingPalaceColor(RoomId);
        bool showPrice = !retry && cost > 0;
        changeColorButton.interactable = !colorBusy && (retry || cost.HasValue);
        changeColorLabel.text = retry ? "بررسی درخواست" : cost > 0 ? "خرید رنگ" : "تغییر رنگ";
        colorCostLabel.text = showPrice ? cost.Value.ToString("N0") : string.Empty;
        colorCoinIcon.SetActive(showPrice);

        var labelRect = changeColorLabel.rectTransform;
        float shift = showPrice ? 0f : .5f - (purchaseLabelAnchors.x + purchaseLabelAnchors.y) * .5f;
        labelRect.anchorMin = new Vector2(purchaseLabelAnchors.x + shift, labelRect.anchorMin.y);
        labelRect.anchorMax = new Vector2(purchaseLabelAnchors.y + shift, labelRect.anchorMax.y);
    }

    private void ApplyColor()
    {
        if (closing || colorBusy || GachaService.IsBusy) return;
        bool retry = GachaService.HasPendingPalaceColor(RoomId);
        int? cost = PreviewCost;
        if (!retry && (!cost.HasValue || GachaService.HasPendingOperation)) return;
        if (!retry && cost > CurrencyManager.Coin)
        {
            ShowColorCoinShortage(cost.Value);
            return;
        }

        colorBusy = true;
        RenderColors();
        ColorChangeRequested?.Invoke(RoomId);
        if (retry) GachaService.RetryPending(ColorCommitted, ColorFailed);
        else GachaService.SetPalaceColor(RoomId, previewColor, cost.Value, ColorCommitted, ColorFailed);
    }

    private void ColorCommitted(JObject receipt)
    {
        if (!this) return;
        colorBusy = false;
        if ((int)receipt["CoinCost"] > 0)
        {
            previewColor = null;
            purchasedColorRevision = (long)receipt["Revision"];
            Dismiss();
            if (!gameObject.activeInHierarchy) CompleteColorPurchase();
            return;
        }

        ClearPreview();
        ColorRevealCanceled?.Invoke(RoomId);
        if (isActiveAndEnabled && !closing) Render(GachaService.StateSnapshot);
        if (GachaService.Revision < (long)receipt["Revision"]) GachaService.Refresh();
    }

    private void CompleteColorPurchase()
    {
        if (!(purchasedColorRevision is long revision)) return;
        purchasedColorRevision = null;
        if (GachaService.Revision >= revision) ColorPurchased?.Invoke(RoomId);
        else
            GachaService.Refresh(_ => { if (this) ColorPurchased?.Invoke(RoomId); },
                code => { if (this) ColorFailed(code); });
    }

    private void ColorFailed(string code)
    {
        if (!this) return;
        colorBusy = false;
        ColorRevealCanceled?.Invoke(RoomId);
        GameLog.LogWarning("[Gacha] Palace color failed: " + code);
        if (!isActiveAndEnabled || closing) return;

        RenderColors();
        if (code == "InsufficientCoin" && PreviewCost is int cost)
            CurrencyManager.Refresh(() =>
            {
                if (this && isActiveAndEnabled && !closing && PreviewCost == cost) ShowColorCoinShortage(cost);
            });
        else if (code == "PriceChanged" || code == "PalaceColorLocked") GachaService.Refresh();
    }

    private void ShowColorCoinShortage(int cost)
    {
        if (NotEnoughCurrencyManager.Instance)
            NotEnoughCurrencyManager.Instance.HandleCoinShortage(cost,
                cash => CurrencyManager.ExchangeCashForCoin(cash, null,
                    code => GameLog.LogWarning("[Gacha] Coin exchange failed: " + code)),
                Dismiss);
    }
}

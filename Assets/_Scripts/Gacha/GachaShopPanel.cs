using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ScrollRect = UnityEngine.UI.ScrollRect;

public sealed class GachaShopPanel : MonoBehaviour
{
    [SerializeField] private MenuChestFlow rewardView;
    [SerializeField] private ShopChestSlotView[] slots;
    [SerializeField] private GameObject sectionTitle;
    [SerializeField] private GameObject sectionPanel;
    [SerializeField] private ShopChestDetailsView detailsPrefab;
    [SerializeField] private Transform popupParent;
    [SerializeField] private ScrollRect shopScroll;
    [SerializeField] private RectTransform cashSectionTitle;

    private ShopChestDetailsView details;
    private JArray catalog;
    private readonly HashSet<string> availableRarities = new HashSet<string>();
    private ShopChestSlotView selection;
    private string status;
    private int? rejectedCashBalance;
    private bool buying;
    private bool loadingCatalog;
    private bool catalogNeedsRefresh;

    private void Awake()
    {
        foreach (var slot in slots)
            slot.Bind(() => Open(slot));
    }

    private void OnEnable()
    {
        GachaService.StateChanged += ReadCatalog;
        GachaService.CatalogChanged += ReadCatalog;
        ProgressManager.OnXpChanged += OnProgressChanged;
        CurrencyManager.OnCashChanged += OnCashChanged;
        ReadCatalog();
    }

    private void OnDisable()
    {
        GachaService.StateChanged -= ReadCatalog;
        GachaService.CatalogChanged -= ReadCatalog;
        ProgressManager.OnXpChanged -= OnProgressChanged;
        CurrencyManager.OnCashChanged -= OnCashChanged;
        Close();
    }

    private void OnDestroy()
    {
        if (details) Destroy(details.gameObject);
    }

    private void OnProgressChanged(int _) => Render();

    private void OnCashChanged(int cash)
    {
        if (rejectedCashBalance.HasValue && rejectedCashBalance.Value != cash)
            rejectedCashBalance = null;
        Render();
    }

    private void ReadCatalog()
    {
        var snapshot = GachaService.CatalogSnapshot;
        catalog = snapshot?["Chests"] as JArray;
        availableRarities.Clear();
        int? roomStage = (int?)GachaService.StateSnapshot?["RoomStage"];
        if (roomStage.HasValue && snapshot?["Items"] is JArray items)
        {
            foreach (var item in items.OfType<JObject>())
            {
                string rarity = (string)item["Rarity"];
                int? unlockStage = (int?)item["UnlockRoomLevel"];
                if (rarity != null && unlockStage <= roomStage)
                    availableRarities.Add(rarity);
            }
        }
        Render();
    }

    private void Open(ShopChestSlotView slot)
    {
        if (buying) return;
        if (!details)
        {
            details = Instantiate(detailsPrefab, popupParent, false);
            details.Bind(Confirm, Close);
        }

        selection = slot;
        status = null;
        rejectedCashBalance = null;
        Render();
        AutoPanelAnimator.OpenPopup(details.gameObject);

        if (!Tetra.TetraServer.IsOnline || ProgressManager.CurrentLevel < ProgressManager.PalaceLevel) return;
        if (catalog == null || catalogNeedsRefresh) LoadCatalog();
        if (!GachaService.IsReady && !GachaService.IsLocked) GachaService.Refresh(null, ShowLoadError);
    }

    private void Close()
    {
        selection = null;
        if (details) details.gameObject.SetActive(false);
    }

    private void LoadCatalog()
    {
        if (loadingCatalog) return;

        loadingCatalog = true;
        GachaService.LoadCatalog(_ =>
        {
            if (!this) return;
            loadingCatalog = false;
            catalogNeedsRefresh = false;
            Render();
        }, code =>
        {
            if (!this) return;
            loadingCatalog = false;
            ShowLoadError(code);
        });
    }

    private void ShowLoadError(string code)
    {
        if (!this || !selection || buying) return;
        status = code == "GachaLocked" ? "فروشگاه صندوق هنوز در دسترس نیست." : "اطلاعات صندوق دریافت نشد.";
        Render();
    }

    private JObject FindOffer(string offer)
    {
        return catalog?.OfType<JObject>().FirstOrDefault(chest => (string)chest["Name"] == offer);
    }

    private static JObject RewardRow(JObject offer, int level)
    {
        // The catalog contains one server-evaluated reward row per account level.
        return (offer?["Rows"] as JArray)?.OfType<JObject>()
            .LastOrDefault(row => ((int?)row["AccountLevel"] ?? int.MaxValue) <= level);
    }

    private static int Cost(JObject offer) => (int?)offer?["CashCost"] ?? 0;

    private static int UnlockLevel(JObject offer)
    {
        return Mathf.Max(ProgressManager.PalaceLevel, (int?)offer?["UnlockAccountLevel"] ?? 0);
    }

    private bool CanConfirmOffer(int level, int unlockLevel, int cost, JObject row)
    {
        return level >= unlockLevel && !GachaService.IsLocked && !catalogNeedsRefresh && cost > 0 && row != null;
    }

    private bool HasCashShortage(int cost) => CurrencyManager.Cash < cost || rejectedCashBalance.HasValue;

    private void Render()
    {
        int level = ProgressManager.CurrentLevel;
        bool showChests = ProgressManager.UsesAccountProgression && level >= ProgressManager.PalaceLevel;
        sectionTitle.SetActive(showChests);
        sectionPanel.SetActive(showChests);
        if (!showChests)
        {
            Close();
            return;
        }

        foreach (var slot in slots)
        {
            var offer = FindOffer(slot.Offer);
            slot.Render(Cost(offer), UnlockLevel(offer), level, !buying);
        }

        if (!selection || !details) return;

        var selectedOffer = FindOffer(selection.Offer);
        int cost = Cost(selectedOffer);
        int unlockLevel = UnlockLevel(selectedOffer);
        var row = RewardRow(selectedOffer, level);
        bool retry = GachaService.HasPendingChestPurchase(selection.Offer);
        bool online = Tetra.TetraServer.IsOnline;
        bool unlocked = level >= unlockLevel && !GachaService.IsLocked;
        bool cashShort = !retry && cost > 0 && HasCashShortage(cost);
        bool canConfirm = CanConfirmOffer(level, unlockLevel, cost, row) &&
            (cashShort || GachaService.IsReady && !GachaService.HasPendingOperation);

        string message = status;
        if (buying) message = "در حال بررسی خرید…";
        else if (!online) message = "برای خرید به اینترنت وصل شو.";
        else if (level < unlockLevel) message = $"در سطح {unlockLevel} حساب باز می‌شود.";
        else if (!unlocked) message = "فروشگاه صندوق هنوز در دسترس نیست.";
        else if (retry && string.IsNullOrEmpty(message)) message = "خرید قبلی هنوز در انتظار بررسی است.";
        else if (cashShort && string.IsNullOrEmpty(message)) message = "اسکناس کافی نیست.";
        else if (GachaService.HasPendingOperation && !cashShort && string.IsNullOrEmpty(message))
            message = "اول درخواست قبلی را بررسی کن.";
        else if (string.IsNullOrEmpty(message) && (row == null || cost <= 0 || !GachaService.IsReady))
            message = "در حال دریافت اطلاعات صندوق…";

        details.Render(MenuChestFlow.Title(selection.Offer), row, availableRarities, cost, cashShort, retry,
            !buying && online && (retry || canConfirm), !buying, message);
    }

    private void Confirm()
    {
        if (!selection || buying || !Tetra.TetraServer.IsOnline) return;

        string offer = selection.Offer;
        bool retry = GachaService.HasPendingChestPurchase(offer);
        var config = FindOffer(offer);
        int cost = Cost(config);
        if (!retry)
        {
            int level = ProgressManager.CurrentLevel;
            if (!CanConfirmOffer(level, UnlockLevel(config), cost, RewardRow(config, level)))
                return;

            if (HasCashShortage(cost))
            {
                ShowCashShortage(cost, rejectedCashBalance.HasValue);
                return;
            }

            if (!GachaService.IsReady || GachaService.HasPendingOperation) return;
        }

        if (GachaService.IsBusy)
        {
            status = "درخواست دیگری در حال بررسی است.";
            Render();
            return;
        }

        buying = true;
        status = null;
        Render();

        void Complete(JObject receipt)
        {
            if (!this) return;
            buying = false;
            var result = receipt["Result"] as JObject ?? receipt;
            if (result["Reward"] is JObject reward)
            {
                Close();
                Render();
                if (rewardView) rewardView.ShowPurchasedReward(reward, offer);
            }
            else
            {
                PurchaseFailed("InvalidGachaResponse", cost);
            }
        }

        if (retry) GachaService.RetryPending(Complete, code => PurchaseFailed(code, cost));
        else GachaService.BuyChest(offer, cost, Complete, code => PurchaseFailed(code, cost));
    }

    private void PurchaseFailed(string code, int cost)
    {
        if (!this) return;

        buying = false;
        status = code switch
        {
            "InsufficientCash" => null,
            "GachaLocked" or "OfferLocked" => "فروشگاه صندوق هنوز در دسترس نیست.",
            "PriceChanged" => "قیمت تغییر کرد. مبلغ جدید را بررسی کن.",
            "GachaTimeout" or "GachaTransportError" or "GachaOffline" => "ارتباط قطع شد. خرید قبلی را بررسی کن.",
            _ => "خرید انجام نشد."
        };

        if (code == "InsufficientCash")
        {
            rejectedCashBalance = CurrencyManager.Cash;
            if (selection) ShowCashShortage(cost, true);
            CurrencyManager.Refresh();
        }
        if (code == "PriceChanged")
        {
            catalogNeedsRefresh = true;
            LoadCatalog();
        }
        Render();
    }

    private void ShowCashShortage(int cost, bool serverConfirmed)
    {
        if (NotEnoughCurrencyManager.Instance)
            NotEnoughCurrencyManager.Instance.HandleCashShortage(cost, GoToCashSection, serverConfirmed);
    }

    private void GoToCashSection()
    {
        if (!this) return;
        Close();
        Canvas.ForceUpdateCanvases();
        var content = shopScroll.content;
        var viewport = shopScroll.viewport;
        float scrollableHeight = content.rect.height - viewport.rect.height;
        if (scrollableHeight <= 0f) return;

        var titleTop = cashSectionTitle.TransformPoint(new Vector3(0f, cashSectionTitle.rect.yMax));
        float distanceFromTop = content.rect.yMax - content.InverseTransformPoint(titleTop).y;
        shopScroll.StopMovement();
        shopScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(distanceFromTop / scrollableHeight);
    }
}

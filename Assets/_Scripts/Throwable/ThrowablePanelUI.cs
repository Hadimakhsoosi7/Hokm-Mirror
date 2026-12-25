using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;
using TMPro;

public class ThrowablePanelUI : MonoBehaviour
{
    [Header("Panel Settings")]
    public GameObject panelContainer;       // خود پنل که خاموش و روشن می‌شود
    public RectTransform panelRect;         // ترانسفورم پنل برای جابجایی

    [Tooltip("Additional offset in canvas units after placing the panel beside the target.")]
    public Vector2[] panelOffsets = new Vector2[4];

    public Button backgroundCloseButton;    // (جدید): دکمه نامرئی پس‌زمینه برای بستن پنل

    public Transform itemsParent;
    public ThrowableItemUI itemPrefab;
    public ThrowableDatabase database;

    [Header("Locked Item Notification")]
    public TMP_Text notificationText;
    public CanvasGroup notificationGroup;
    [Min(0.1f)] public float notificationDuration = 3f;
    private Coroutine notificationRoutine;
    private ThrowablePanelView panelView;

    [Header("Currency Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;

    [Header("Profile Add Buttons")]
    public Image[] profileAddButtonImages;

    [Header("Animation")]
    public ThrowableAnimator throwableAnimator;

    private int activeTargetSeatIndex = -1;
    private Dictionary<string, ThrowableNetworkManager.Offer> offers = new Dictionary<string, ThrowableNetworkManager.Offer>();
    private int catalogRequest;
    private bool purchasePending;
    private string retryRequestId, retryItemId, retrySessionId;
    private string retryContentId;
    private int retryTarget = -1;

    public HokmGameSession session;

    private void Start()
    {
        HideNotification();
        panelContainer.SetActive(false);

        if (panelRect == null && panelContainer != null)
        {
            panelRect = panelContainer.GetComponent<RectTransform>();
        }

        // --- تنظیم دکمه بستن ---
        if (backgroundCloseButton != null)
        {
            backgroundCloseButton.onClick.RemoveAllListeners();
            backgroundCloseButton.onClick.AddListener(ClosePanel);
        }

    }

    public void OpenPanel(int targetSeatIndex)
    {
        HideNotification();
        activeTargetSeatIndex = targetSeatIndex;
        panelContainer.SetActive(true);

        Image targetButton = profileAddButtonImages != null && targetSeatIndex >= 0 &&
            targetSeatIndex < profileAddButtonImages.Length ? profileAddButtonImages[targetSeatIndex] : null;
        Vector2 offset = panelOffsets != null && targetSeatIndex >= 0 && targetSeatIndex < panelOffsets.Length
            ? panelOffsets[targetSeatIndex] : Vector2.zero;
        var view = GetPanelView();
        if (view == null || !view.PositionPanel(panelRect, targetButton != null ? targetButton.rectTransform : null, targetSeatIndex, offset))
        {
            if (panelRect != null && targetButton != null)
            {
                panelRect.position = targetButton.rectTransform.position;
                panelRect.anchoredPosition += offset;
            }
            view?.FitPanelToCanvas(panelRect);
        }
        RefreshCatalog();
    }

    public void ClosePanel()
    {
        HideNotification();
        GetPanelView()?.ClearPositioning();
        catalogRequest++;
        panelContainer.SetActive(false);
        activeTargetSeatIndex = -1;
    }

    private void OnDisable()
    {
        HideNotification();
    }

    private void HideNotification()
    {
        GetPanelView()?.HideNotificationPopup();
        if (notificationRoutine != null)
        {
            StopCoroutine(notificationRoutine);
            notificationRoutine = null;
        }
        if (notificationText != null) notificationText.gameObject.SetActive(false);
        if (notificationGroup != null) notificationGroup.alpha = 0f;
    }

    private void ShowLockedNotification(ThrowableNetworkManager.Offer offer)
    {
        string title = PalaceItemTitle(offer.palaceItemId);
        string message = "برای استفاده از این پرتاب‌کردنی، «" + title + "» باید به سطح " + offer.requiredLevel + " برسد.";
        HideNotification();
        if (notificationText == null) { ShowError(message); return; }
        // Write the raw source before OnEnable so localization cannot restore the authored warning.
        if (notificationText is RTLTMPro.RTLTextMeshPro rtl)
        {
            rtl.text = message;
            rtl.UpdateText();
        }
        else notificationText.text = message;
        notificationText.raycastTarget = false;
        if (notificationGroup != null)
        {
            notificationGroup.alpha = 1f;
            notificationGroup.interactable = false;
            notificationGroup.blocksRaycasts = false;
        }
        notificationText.gameObject.SetActive(true);
        var localized = notificationText.GetComponent<RTLLocalizationStudio.LocalizedLabel>();
        if (localized != null) localized.RefreshWrittenText();
        if (GetPanelView()?.ShowNotificationPopup() == true) return;
        notificationRoutine = StartCoroutine(HideNotificationAfterDelay());
    }

    private IEnumerator HideNotificationAfterDelay()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, notificationDuration));
        notificationRoutine = null;
        HideNotification();
    }

    private static string PalaceItemTitle(int itemId)
    {
        // Gameplay can open before the palace catalog is loaded. These are display labels only.
        string fallback;
        switch (itemId)
        {
            case 14: fallback = "چرخ چایی"; break;
            case 7: fallback = "صندوقچه"; break;
            case 9: fallback = "گرامافون"; break;
            case 4: fallback = "گیاه"; break;
            case 10: fallback = "ساعت"; break;
            case 13: fallback = "صندلی‌های کوچک"; break;
            case 12: fallback = "آتشدان"; break;
            case 8: fallback = "مجسمه شیر"; break;
            case 3: fallback = "فرش"; break;
            case 11: fallback = "کتابخانه"; break;
            default: fallback = "آیتم قصر"; break;
        }
        var items = GachaService.CatalogSnapshot?["Items"] as Newtonsoft.Json.Linq.JArray;
        if (items != null)
            foreach (var item in items)
                if ((int?)item["ItemId"] == itemId)
                    return GachaText.ItemTitle(item["Title"], fallback);
        return fallback;
    }

    private void RefreshCatalog()
    {
        int request = ++catalogRequest;
        offers.Clear();
        GenerateItems(true);
        ThrowableNetworkManager.FetchThrowableCatalog(result =>
        {
            if (!this || request != catalogRequest || activeTargetSeatIndex < 0) return;
            offers = result;
            GenerateItems();
        }, error =>
        {
            if (!this || request != catalogRequest || activeTargetSeatIndex < 0) return;
            ShowError(error);
        });
    }

    private void ShowError(string message)
    {
        var ui = FindObjectOfType<HokmUIManager>();
        if (ui != null) ui.ShowWarningToast(message);
        else GameLog.LogWarning(message);
    }

    private ThrowablePanelView GetPanelView()
    {
        if (panelView == null && panelContainer != null) panelView = panelContainer.GetComponent<ThrowablePanelView>();
        return panelView;
    }

    private static void ClearItems(Transform parent)
    {
        if (parent == null) return;
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    private void GenerateItems(bool resetScroll = false)
    {
        var view = GetPanelView();
        Transform openParent = view != null && view.UnlockedParent != null ? view.UnlockedParent : itemsParent;
        Transform closedParent = view != null && view.LockedParent != null ? view.LockedParent : openParent;
        ClearItems(openParent);
        if (closedParent != openParent) ClearItems(closedParent);
        int openCount = 0, closedCount = 0;
        if (database == null || database.items == null || openParent == null) return;

        foreach (var item in database.items)
        {
            if (item == null) continue;
            int price = 0;
            Sprite currSprite = coinSprite;
            offers.TryGetValue(item.itemId, out var offer);
            if (offer != null)
            {
                int coinCost = offer.coinCost;
                int cashCost = offer.cashCost;

                if (coinCost > 0)
                {
                    price = coinCost;
                    currSprite = coinSprite;
                }
                else if (cashCost > 0)
                {
                    price = cashCost;
                    currSprite = cashSprite;
                }
            }

            bool locked = offer != null && offer.available && !offer.unlocked;
            Transform parent = locked ? closedParent : openParent;
            if (locked) closedCount++; else openCount++;
            ThrowableItemUI uiItem = Instantiate(itemPrefab, parent);
            uiItem.Setup(item, price, currSprite, activeTargetSeatIndex, OnItemSelected);
            uiItem.SetAvailability(offer, purchasePending);
        }
        if (view != null) view.RefreshSections(openCount, closedCount, resetScroll);
    }

    private void OnItemSelected(string itemId, int targetSeat, Sprite itemIcon)
    {
        if (purchasePending || !offers.TryGetValue(itemId, out var offer) || !offer.available) return;
        if (!offer.unlocked)
        {
            ShowLockedNotification(offer);
            return;
        }
        if (session == null || !session.CanThrowItemAt(ToPlayerIndex(targetSeat))) return;
        int coinCost = offer.coinCost;
        int cashCost = offer.cashCost;

        if (coinCost > 0 && !CurrencyManager.HasEnoughCoin(coinCost))
        {
            if (NotEnoughCurrencyManager.Instance != null)
            {
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(coinCost,
                    onPayWithCashConfirmed: (requiredCash) =>
                    {
                        CurrencyManager.ExchangeCashForCoin(requiredCash,
                            onSuccess: () => ProceedToThrow(itemId, targetSeat),
                            onError: (error) => Debug.LogError("تبدیل پول ناموفق بود: " + error)
                        );
                    },
                    onGoToStoreClicked: () =>
                    {
                        var uiManager = FindObjectOfType<HokmUIManager>();
                        if (uiManager != null)
                        {
                            uiManager.ShowWarningToast("اسکناس کافی نیست! لطفاً بعد از بازی به فروشگاه مراجعه کنید.");
                        }
                        ClosePanel();
                    }
                );
            }
            return;
        }

        if (cashCost > 0 && !CurrencyManager.HasEnoughCash(cashCost))
        {
            if (NotEnoughCurrencyManager.Instance != null)
            {
                NotEnoughCurrencyManager.Instance.HandleCashShortage(cashCost,
                    onGoToStoreClicked: () =>
                    {
                        var uiManager = FindObjectOfType<HokmUIManager>();
                        if (uiManager != null)
                        {
                            uiManager.ShowWarningToast("اسکناس کافی نیست! لطفاً بعد از بازی به فروشگاه مراجعه کنید.");
                        }
                        ClosePanel();
                    }
                );
            }
            return;
        }

        ProceedToThrow(itemId, targetSeat);
    }

    private void ProceedToThrow(string itemId, int targetSeat)
    {
        int targetPlayerIndex = ToPlayerIndex(targetSeat);
        if (purchasePending || session == null || !session.CanThrowItemAt(targetPlayerIndex)) return;
        if (!offers.TryGetValue(itemId, out var offer) || !offer.available || !offer.unlocked) return;
        var throwingSession = session;
        string sessionId = throwingSession.Id;
        if (retryRequestId == null || retryItemId != itemId || retryTarget != targetPlayerIndex || retrySessionId != sessionId)
        {
            retryContentId = "";
            var definition = database != null ? database.GetItem(itemId) : null;
            if (itemId == "HafezFortune" && (definition == null || definition.fortunes == null ||
                !definition.fortunes.TryPickRandomId(out retryContentId)))
            {
                ShowError("در حال حاضر فالی برای نمایش آماده نیست.");
                return;
            }
            retryRequestId = System.Guid.NewGuid().ToString("N");
            retryItemId = itemId;
            retryTarget = targetPlayerIndex;
            retrySessionId = sessionId;
        }
        purchasePending = true;
        GenerateItems();
        ThrowableNetworkManager.BuyAndThrowItem(itemId, targetSeat, sessionId, targetPlayerIndex, retryRequestId,
            onApproved: receipt =>
            {
                purchasePending = false;
                retryRequestId = null;
                if (throwingSession != null && throwingSession.Id == sessionId)
                    throwingSession.RequestThrowItem(targetPlayerIndex, itemId, receipt);
                if (this) ClosePanel();
            },
            onError: (errorMsg, retryable) =>
            {
                purchasePending = false;
                if (!retryable) retryRequestId = null;
                if (!this) return;
                ShowError(errorMsg);
                if (activeTargetSeatIndex >= 0) RefreshCatalog();
            }, contentId: retryContentId);
    }

    private int ToPlayerIndex(int seatIndex)
    {
        if (session == null) return seatIndex;
        return (seatIndex + session.MyPlayerIndex) % 4;
    }
}

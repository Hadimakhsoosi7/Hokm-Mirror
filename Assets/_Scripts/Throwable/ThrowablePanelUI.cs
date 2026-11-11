using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ThrowablePanelUI : MonoBehaviour
{
    [Header("Panel Settings")]
    public GameObject panelContainer;       // خود پنل که خاموش و روشن می‌شود
    public RectTransform panelRect;         // ترانسفورم پنل برای جابجایی

    // (تغییر جدید): آرایه‌ای برای ۴ بازیکن تا بتوانی مکان پنل را برای هرکدام جداگانه تنظیم کنی
    public Vector2[] panelOffsets = new Vector2[4] {
        new Vector2(0f, 150f),   // جایگاه 0 (معمولاً پایین)
        new Vector2(-150f, 0f),  // جایگاه 1 (معمولاً راست)
        new Vector2(0f, -150f),  // جایگاه 2 (معمولاً بالا)
        new Vector2(150f, 0f)    // جایگاه 3 (معمولاً چپ)
    };

    public Button backgroundCloseButton;    // (جدید): دکمه نامرئی پس‌زمینه برای بستن پنل

    public Transform itemsParent;
    public ThrowableItemUI itemPrefab;
    public ThrowableDatabase database;

    [Header("Currency Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;

    [Header("Profile Add Buttons")]
    public Image[] profileAddButtonImages;

    [Header("Animation")]
    public ThrowableAnimator throwableAnimator;

    private int activeTargetSeatIndex = -1;
    private Dictionary<string, int[]> currentPrices = new Dictionary<string, int[]>();

    public HokmGameSession session;

    private void Start()
    {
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

        ThrowableNetworkManager.FetchThrowablePrices((prices) =>
        {
            currentPrices = prices;
        });
    }

    public void OpenPanel(int targetSeatIndex)
    {
        activeTargetSeatIndex = targetSeatIndex;
        panelContainer.SetActive(true);

        // --- منطق جدید جابجایی پنل با آفست‌های مجزا ---
        if (panelRect != null && targetSeatIndex >= 0 && targetSeatIndex < profileAddButtonImages.Length)
        {
            Image targetButton = profileAddButtonImages[targetSeatIndex];
            if (targetButton != null)
            {
                panelRect.position = targetButton.rectTransform.position;

                // گرفتن آفست مخصوص همان Seat Index
                Vector2 currentOffset = Vector2.zero;
                if (targetSeatIndex < panelOffsets.Length)
                {
                    currentOffset = panelOffsets[targetSeatIndex];
                }

                panelRect.anchoredPosition += currentOffset;
            }
        }

        GenerateItems();
    }

    public void ClosePanel()
    {
        panelContainer.SetActive(false);
        activeTargetSeatIndex = -1;
    }

    private void GenerateItems()
    {
        foreach (Transform child in itemsParent)
        {
            Destroy(child.gameObject);
        }

        foreach (var item in database.items)
        {
            int price = 0;
            Sprite currSprite = coinSprite;

            if (currentPrices.ContainsKey(item.itemId))
            {
                int coinCost = currentPrices[item.itemId][0];
                int cashCost = currentPrices[item.itemId][1];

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

            ThrowableItemUI uiItem = Instantiate(itemPrefab, itemsParent);
            uiItem.Setup(item, price, currSprite, activeTargetSeatIndex, OnItemSelected);
        }
    }

    private void OnItemSelected(string itemId, int targetSeat, Sprite itemIcon)
    {
        int coinCost = 0;
        int cashCost = 0;

        if (currentPrices.ContainsKey(itemId))
        {
            coinCost = currentPrices[itemId][0];
            cashCost = currentPrices[itemId][1];
        }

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

        ThrowableNetworkManager.BuyAndThrowItem(itemId, targetSeat,
            onSuccess: () =>
            {
                if (session != null)
                {
                    session.RequestThrowItem(targetPlayerIndex, itemId);
                }
                ClosePanel();
            },
            onError: (errorMsg) =>
            {
                GameLog.LogWarning($"Throw Failed: {errorMsg}");
            });
    }

    private int ToPlayerIndex(int seatIndex)
    {
        if (session == null) return seatIndex;
        return (seatIndex + session.MyPlayerIndex) % 4;
    }
}
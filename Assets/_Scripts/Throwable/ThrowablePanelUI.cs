using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ThrowablePanelUI : MonoBehaviour
{
    [Header("Panel Settings")]
    public GameObject panelContainer;       // خود پنل که خاموش و روشن می‌شود
    public Transform itemsParent;           // والدی که پریفب‌ها داخلش ساخته میشن (مثلا یک ScrollRect/Grid)
    public ThrowableItemUI itemPrefab;
    public ThrowableDatabase database;

    [Header("Currency Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;

    [Header("Profile Add Buttons")]
    // عکس دکمه‌های + روی پروفایل هر ۴ بازیکن (ایندکس 0 تا 3)
    public Image[] profileAddButtonImages;

    private int activeTargetSeatIndex = -1;
    private Dictionary<string, int[]> currentPrices = new Dictionary<string, int[]>();

    public HokmGameSession session;

    private void Start()
    {
        panelContainer.SetActive(false);

        // دریافت قیمت‌ها از سرور در ابتدای بازی
        ThrowableNetworkManager.FetchThrowablePrices((prices) =>
        {
            currentPrices = prices;
        });
    }

    /// <summary>
    /// این متد را به رویداد کلیک دکمه + در پروفایل هر بازیکن متصل کنید
    /// </summary>
    public void OpenPanel(int targetSeatIndex)
    {
        activeTargetSeatIndex = targetSeatIndex;
        panelContainer.SetActive(true);
        GenerateItems();
    }

    public void ClosePanel()
    {
        panelContainer.SetActive(false);
        activeTargetSeatIndex = -1;
    }

    private void GenerateItems()
    {
        // پاک کردن آیتم‌های قبلی
        foreach (Transform child in itemsParent)
        {
            Destroy(child.gameObject);
        }

        // ساخت آیتم‌های جدید از دیتابیس
        foreach (var item in database.items)
        {
            int price = 0;
            Sprite currSprite = coinSprite;

            // پیدا کردن قیمت این آیتم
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

            // نمونه‌سازی پریفب
            ThrowableItemUI uiItem = Instantiate(itemPrefab, itemsParent);
            uiItem.Setup(item, price, currSprite, activeTargetSeatIndex, OnItemSelected);
        }
    }

    /// <summary>
    /// وقتی بازیکن روی یکی از آیتم‌های داخل پنل کلیک می‌کند
    /// </summary>
    private void OnItemSelected(string itemId, int targetSeat, Sprite itemIcon)
    {
        // 1. تبدیل Seat Index هدف به Player Index سروری
        int targetPlayerIndex = ToPlayerIndex(targetSeat);

        // 2. درخواست پرداخت از سرور (RPC)
        ThrowableNetworkManager.BuyAndThrowItem(itemId, targetSeat,
            onSuccess: () =>
            {
                // 3. در صورت موفقیت کسر پول، آیکون دکمه را عوض می‌کنیم
                if (targetSeat >= 0 && targetSeat < profileAddButtonImages.Length)
                {
                    if (profileAddButtonImages[targetSeat] != null)
                    {
                        profileAddButtonImages[targetSeat].sprite = itemIcon;
                    }
                }

                // 4. به شبکه خبر می‌دهیم تا انیمیشن برای همه (و خودمان) پخش شود
                if (session != null)
                {
                    session.RequestThrowItem(targetPlayerIndex, itemId);
                }

                // 5. بستن پنل
                ClosePanel();
            },
            onError: (errorMsg) =>
            {
                Debug.LogWarning($"Throw Failed: {errorMsg}");
                // نمایش پیام خطا به کاربر
            });
    }

    private int ToPlayerIndex(int seatIndex)
    {
        if (session == null) return seatIndex;
        return (seatIndex + session.MyPlayerIndex) % 4;
    }
}
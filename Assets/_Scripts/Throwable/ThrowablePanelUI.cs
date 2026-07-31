using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ThrowablePanelUI : MonoBehaviour
{
    [Header("Panel Settings")]
    public GameObject panelContainer;       // خود پنل که خاموش و روشن می‌شود
    public RectTransform panelRect;         // (جدید) ترانسفورم پنل برای جابجایی
    public Vector2 panelOffset = new Vector2(0f, 150f); // (جدید) مقدار فاصله‌ای که پنل باید از دکمه بالاتر بره

    public Transform itemsParent;
    public ThrowableItemUI itemPrefab;
    public ThrowableDatabase database;

    [Header("Currency Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;

    [Header("Profile Add Buttons")]
    // عکس دکمه‌های + یا کادو روی پروفایل هر ۴ بازیکن (ایندکس 0 تا 3)
    public Image[] profileAddButtonImages;

    [Header("Animation")]
    public ThrowableAnimator throwableAnimator;

    private int activeTargetSeatIndex = -1;
    private Dictionary<string, int[]> currentPrices = new Dictionary<string, int[]>();

    public HokmGameSession session;

    private void Start()
    {
        panelContainer.SetActive(false);

        // اگر در اینسپکتور ست نکرده بودی، خودش پیدا می‌کنه
        if (panelRect == null && panelContainer != null)
        {
            panelRect = panelContainer.GetComponent<RectTransform>();
        }

        // دریافت قیمت‌ها از سرور در ابتدای بازی
        ThrowableNetworkManager.FetchThrowablePrices((prices) =>
        {
            currentPrices = prices;
        });
    }

    /// <summary>
    /// این متد را به رویداد کلیک دکمه کادو در پروفایل هر بازیکن متصل کنید
    /// </summary>
    public void OpenPanel(int targetSeatIndex)
    {
        activeTargetSeatIndex = targetSeatIndex;
        panelContainer.SetActive(true);

        // --- منطق جدید جابجایی پنل ---
        if (panelRect != null && targetSeatIndex >= 0 && targetSeatIndex < profileAddButtonImages.Length)
        {
            Image targetButton = profileAddButtonImages[targetSeatIndex];
            if (targetButton != null)
            {
                // ۱. ابتدا پنل را دقیقاً روی موقعیت جهانی (World Position) دکمه کادو قرار می‌دهیم
                panelRect.position = targetButton.rectTransform.position;

                // ۲. سپس با استفاده از anchoredPosition پنل را بالاتر می‌بریم 
                // استفاده از anchoredPosition باعث می‌شود انکرهای چهارگوشه شما به هم نریزند
                panelRect.anchoredPosition += panelOffset;
            }
        }
        // ------------------------------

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
        int targetPlayerIndex = ToPlayerIndex(targetSeat);

        // --- کد جدید: پیدا کردن پریفب اصلی از دیتابیس ---
        GameObject targetPrefab = null;
        foreach (var item in database.items)
        {
            if (item.itemId == itemId)
            {
                targetPrefab = item.flyPrefab; // استفاده از پریفبِ ست شده در دیتابیس
                break;
            }
        }
        // ---------------------------------------------

        ThrowableNetworkManager.BuyAndThrowItem(itemId, targetSeat,
            onSuccess: () =>
            {
                if (throwableAnimator != null && targetPrefab != null)
                {
                    int myUISeatIndex = 0;
                    // حالا به جای itemIcon، خود targetPrefab رو می‌فرستیم
                    throwableAnimator.PlayThrowAnimation(myUISeatIndex, targetSeat, targetPrefab);
                }

                if (session != null)
                {
                    session.RequestThrowItem(targetPlayerIndex, itemId);
                }

                ClosePanel();
            },
            onError: (errorMsg) =>
            {
                Debug.LogWarning($"Throw Failed: {errorMsg}");
            });
    }

    private int ToPlayerIndex(int seatIndex)
    {
        if (session == null) return seatIndex;
        return (seatIndex + session.MyPlayerIndex) % 4;
    }
}
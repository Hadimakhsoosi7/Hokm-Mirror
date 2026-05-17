using UnityEngine;
using UnityEngine.UI;
using System;

public class SkinShopItemUI : MonoBehaviour
{
    // این ایونت استاتیک کمک می‌کند وقتی یک اسکین انتخاب شد، بقیه آیتم‌های فروشگاه هم ظاهرشان را آپدیت کنند
    public static event Action OnAnySkinChanged;

    [Header("Skin Config")]
    [SerializeField] private string targetSkinName;
    [SerializeField] private CardSpriteData cardSpriteData;

    [Header("State Objects (From Hierarchy)")]
    [SerializeField] private GameObject buyStateObj;        // وصل کن به آبجکت BuyButton
    [SerializeField] private GameObject chooseStateObj;     // وصل کن به آبجکت ChooseImage
    [SerializeField] private GameObject alreadyChosenObj;   // وصل کن به آبجکت AlreadyChosen

    [Header("Buttons")]
    [SerializeField] private Button buyButton;      // کامپوننت Button روی آبجکت BuyButton
    [SerializeField] private Button chooseButton;   // کامپوننت Button روی آبجکت ChooseImage

    private void OnEnable()
    {
        OnAnySkinChanged += UpdateVisualState;

        if (buyButton != null) buyButton.onClick.AddListener(OnBuyClicked);
        if (chooseButton != null) chooseButton.onClick.AddListener(OnChooseClicked);

        UpdateVisualState();
    }

    private void OnDisable()
    {
        OnAnySkinChanged -= UpdateVisualState;

        if (buyButton != null) buyButton.onClick.RemoveListener(OnBuyClicked);
        if (chooseButton != null) chooseButton.onClick.RemoveListener(OnChooseClicked);
    }

    /// <summary>
    /// یکی از 3 حالت گرافیکی را بر اساس دیتای سرور روشن و بقیه را خاموش می‌کند
    /// </summary>
    private void UpdateVisualState()
    {
        if (SkinManager.CurrentSkin == targetSkinName)
        {
            // حالت ۳: داریم و انتخاب شده است
            buyStateObj.SetActive(false);
            chooseStateObj.SetActive(false);
            alreadyChosenObj.SetActive(true);
        }
        else if (SkinManager.HasSkin(targetSkinName))
        {
            // حالت ۲: داریم ولی انتخاب نشده
            buyStateObj.SetActive(false);
            chooseStateObj.SetActive(true);
            alreadyChosenObj.SetActive(false);

            if (chooseButton != null) chooseButton.interactable = true;
        }
        else
        {
            // حالت ۱: نداریم (باید بخریم)
            buyStateObj.SetActive(true);
            chooseStateObj.SetActive(false);
            alreadyChosenObj.SetActive(false);

            if (buyButton != null) buyButton.interactable = true;
        }
    }

    private void OnBuyClicked()
    {
        if (buyButton != null) buyButton.interactable = false; // جلوگیری از اسپم کلیک

        SkinManager.BuySkin(targetSkinName,
            onSuccess: () =>
            {
                ApplyAndNotify();
            },
            onError: (errorMsg) =>
            {
                Debug.LogWarning($"[SkinShop] Buy Error: {errorMsg}");
                if (buyButton != null) buyButton.interactable = true; // در صورت خطا، دکمه دوباره فعال شود
            });
    }

    private void OnChooseClicked()
    {
        if (chooseButton != null) chooseButton.interactable = false;

        SkinManager.SelectSkin(targetSkinName,
            onSuccess: () =>
            {
                ApplyAndNotify();
            },
            onError: (errorMsg) =>
            {
                Debug.LogWarning($"[SkinShop] Select Error: {errorMsg}");
                if (chooseButton != null) chooseButton.interactable = true;
            });
    }

    private void ApplyAndNotify()
    {
        // اعمال گرافیک جدید در بازی
        if (cardSpriteData != null)
        {
            cardSpriteData.SetSkin(targetSkinName);
        }

        // خبر دادن به تمام آیتم‌های فروشگاه که اسکین عوض شده تا ظاهرشان را آپدیت کنند
        OnAnySkinChanged?.Invoke();
    }
}
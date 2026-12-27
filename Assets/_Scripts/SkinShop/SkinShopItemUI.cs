using UnityEngine;
using UnityEngine.UI;
using System;

public class SkinShopItemUI : MonoBehaviour
{
    public static event Action OnAnySkinChanged;

    public enum CurrencyType { Coin, Cash }

    [Header("Skin Config")]
    [SerializeField] private string targetSkinName;
    [SerializeField] private CardSpriteData cardSpriteData;

    [Header("Price Config")]
    [SerializeField] private int price;
    [SerializeField] private CurrencyType currencyType;

    [Header("State Objects (From Hierarchy)")]
    [SerializeField] private GameObject buyStateObj;
    [SerializeField] private GameObject chooseStateObj;
    [SerializeField] private GameObject alreadyChosenObj;

    [Header("Buttons")]
    [SerializeField] private Button buyButton;
    [SerializeField] private Button chooseButton;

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

    private void UpdateVisualState()
    {
        if (SkinManager.CurrentSkin == targetSkinName)
        {
            buyStateObj.SetActive(false);
            chooseStateObj.SetActive(false);
            alreadyChosenObj.SetActive(true);
        }
        else if (SkinManager.HasSkin(targetSkinName))
        {
            buyStateObj.SetActive(false);
            chooseStateObj.SetActive(true);
            alreadyChosenObj.SetActive(false);

            if (chooseButton != null) chooseButton.interactable = true;
        }
        else
        {
            buyStateObj.SetActive(true);
            chooseStateObj.SetActive(false);
            alreadyChosenObj.SetActive(false);

            if (buyButton != null) buyButton.interactable = true;
        }
    }

    private void OnBuyClicked()
    {
        // بررسی نوع ارز و موجودی قبل از هر اقدامی
        if (currencyType == CurrencyType.Cash)
        {
            if (CurrencyManager.HasEnoughCash(price))
            {
                SendBuyRequestToServer();
            }
            else
            {
                // باز کردن پنل کمبود اسکناس (هدایت به فروشگاه)
                NotEnoughCurrencyManager.Instance.HandleCashShortage(price, OnGoToStoreClicked);
            }
        }
        else // حالت خرید با کوین (Coin)
        {
            if (CurrencyManager.HasEnoughCoin(price))
            {
                SendBuyRequestToServer();
            }
            else
            {
                // باز کردن پنل کمبود کوین و پیشنهاد تبدیل اسکناس به کوین
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(
                    requiredCoins: price,
                    onPayWithCashConfirmed: (cashCost) =>
                    {
                        // قفل کردن دکمه برای جلوگیری از اسپم در حین تبادل مالی با سرور
                        if (buyButton != null) buyButton.interactable = false;

                        // ۱. اول اسکناس را در سرور به کوین تبدیل میکنیم
                        CurrencyManager.ExchangeCashForCoin(
                            cashToSpend: cashCost,
                            onSuccess: () =>
                            {
                                // ۲. تبدیل با موفقیت انجام شد، حالا مستقیم اسکین را می‌خریم
                                SendBuyRequestToServer();
                            },
                            onError: (errorMsg) =>
                            {
                                GameLog.LogWarning($"[SkinShop] Exchange Failed: {errorMsg}");
                                if (buyButton != null) buyButton.interactable = true;
                            }
                        );
                    },
                    onGoToStoreClicked: OnGoToStoreClicked
                );
            }
        }
    }

    private void SendBuyRequestToServer()
    {
        if (buyButton != null) buyButton.interactable = false;

        SkinManager.BuySkin(targetSkinName,
            onSuccess: () =>
            {
                ApplyAndNotify();
            },
            onError: (errorMsg) =>
            {
                GameLog.LogWarning($"[SkinShop] Buy Error: {errorMsg}");
                if (buyButton != null) buyButton.interactable = true;
            }, price: price, currency: currencyType == CurrencyType.Cash ? "cash" : "coin");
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
                GameLog.LogWarning($"[SkinShop] Select Error: {errorMsg}");
                if (chooseButton != null) chooseButton.interactable = true;
            });
    }

    private void ApplyAndNotify()
    {
        if (cardSpriteData != null)
        {
            cardSpriteData.SetSkin(targetSkinName);
        }

        OnAnySkinChanged?.Invoke();
    }

    private void OnGoToStoreClicked()
    {
        GameLog.Log("[SkinShop] Player redirected to currency shop.");
    }
}

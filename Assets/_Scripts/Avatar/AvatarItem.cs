using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class AvatarItem : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Image AvatarImage;
    [SerializeField] private Button BuyButton;
    [SerializeField] private TMP_Text TextInAppPrice;
    [SerializeField] private Image CoinICON;
    [SerializeField] private GameObject ChooseImage;
    [SerializeField] private GameObject AlreadyChosen;

    public string AvatarKey { get; private set; }
    private int price;
    private Action<AvatarItem> onSelectCallback;

    public void Setup(string key, Sprite sprite, int avatarPrice, Action<AvatarItem> onSelect)
    {
        AvatarKey = key;
        price = avatarPrice;
        onSelectCallback = onSelect;
        AvatarImage.sprite = sprite;

        BuyButton.onClick.RemoveAllListeners();
        BuyButton.onClick.AddListener(OnButtonClick);
        
        Button chooseBtn = ChooseImage.GetComponent<Button>();
        if (chooseBtn != null)
        {
            chooseBtn.onClick.RemoveAllListeners();
            chooseBtn.onClick.AddListener(OnButtonClick);
        }
        
        RefreshUI();
    }

    void OnButtonClick()
    {
        if (AvatarManager.Instance.IsOwned(AvatarKey) || price <= 0)
        {
            onSelectCallback?.Invoke(this);
            RefreshUI();
        }
        else
        {
            // ۱. بررسی می‌کنیم آیا کلاینت فکر می‌کند پولمان می‌رسد؟
            if (CurrencyManager.HasEnoughCoin(price))
            {
                BuyButton.interactable = false;

                AvatarManager.Instance.BuyAvatar(AvatarKey,
                    onSuccess: () =>
                    {
                        BuyButton.interactable = true;
                        RefreshUI();
                    },
                    onError: (errorStr) =>
                    {
                        BuyButton.interactable = true;
                        // ۲. اگر سرور خرید را رد کرد و گفت پول کمه، یعنی کلاینت آپدیت نبوده!
                        if (errorStr.Contains("Insufficient"))
                        {
                            CurrencyManager.Refresh(() => {
                                // چون قیمت واقعی سرور رو نمی‌دونیم، یک قیمت بالاتر الکی می‌دیم که کلاینت مجبور شه پنل کسری رو باز کنه
                                int fakePrice = CurrencyManager.Coin + 1000;
                                ShowShortagePanel(fakePrice);
                            });
                        }
                    }
                );
            }
            else
            {
                // کلاینت از همون اول می‌دونه پولمون کمه، پس پنل رو باز کن
                ShowShortagePanel(price);
            }
        }
    }

    // متد کمکی برای مدیریت پنل‌های کمبود موجودی در AvatarItem.cs
    private void ShowShortagePanel(int requiredCoins)
    {
        if (NotEnoughCurrencyManager.Instance != null)
        {
            NotEnoughCurrencyManager.Instance.HandleCoinShortage(
                requiredCoins,
                onPayWithCashConfirmed: (cashCost) =>
                {
                    CurrencyManager.ExchangeCashForCoin(cashCost,
                        onSuccess: () =>
                        {
                            BuyButton.interactable = false;
                            AvatarManager.Instance.BuyAvatar(AvatarKey,
                                onSuccess: () => { BuyButton.interactable = true; RefreshUI(); },
                                onError: (err) => { BuyButton.interactable = true; }
                            );
                        },
                        onError: (errorMsg) =>
                        {
                            Debug.LogError($"[AvatarItem] خطا در تبدیل اسکناس به سکه: {errorMsg}");
                        }
                    );
                },
                onGoToStoreClicked: () =>
                {
                    // کاربر می‌رود به فروشگاه.
                }
            );
        }
        else
        {
            Debug.LogWarning("[AvatarItem] مدیر کمبود پول (NotEnoughCurrencyManager) در صحنه وجود ندارد!");
        }
    }

    public void RefreshUI()
    {
        // آواتار مال ماست اگر قبلاً خریده باشیمش، یا اگر قیمتش 0 باشه (رایگان باشه)
        bool isOwned = AvatarManager.Instance.IsOwned(AvatarKey) || price <= 0;
        bool isCurrent = (AvatarKey == ProfileManager.CurrentAvatarKey);

        BuyButton.gameObject.SetActive(false);
        TextInAppPrice.gameObject.SetActive(false);
        CoinICON.gameObject.SetActive(false);
        ChooseImage.SetActive(false);
        AlreadyChosen.SetActive(false);

        if (!isOwned)
        {
            // کاربر آواتار را ندارد و رایگان هم نیست -> نمایش دکمه خرید
            BuyButton.gameObject.SetActive(true);
            BuyButton.interactable = true;
            TextInAppPrice.gameObject.SetActive(true);
            TextInAppPrice.text = price.ToString();
            CoinICON.gameObject.SetActive(true);
        }
        else if (isCurrent)
        {
            // کاربر آواتار را دارد (یا رایگان است) و الان انتخابش کرده -> نمایش متن "انتخاب شده"
            AlreadyChosen.SetActive(true);
        }
        else
        {
            // کاربر آواتار را دارد (یا رایگان است) اما انتخابش نکرده -> نمایش دکمه "انتخاب"
            ChooseImage.SetActive(true);
        }
    }

    void OnEnable()
    {
        RefreshUI();
    }
}
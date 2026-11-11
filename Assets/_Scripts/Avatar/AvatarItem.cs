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
    [SerializeField] private Image CashICON; // (اختیاری) بهتر است اسم آیکون را هم به Cash تغییر دهی تا گیج‌کننده نباشد
    [SerializeField] private GameObject ChooseImage;
    [SerializeField] private GameObject AlreadyChosen;

    public string AvatarKey { get; private set; }
    private int price; // این حالا قیمت به اسکناس (Cash) است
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
            // بررسی موجودی اسکناس (Cash) به جای سکه
            if (CurrencyManager.Cash >= price)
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

                        // اگر سرور گفت پول کمه
                        if (errorStr.Contains("Insufficient"))
                        {
                            CurrencyManager.Refresh(() => {
                                // کلاینت را آپدیت کردیم، حالا پنل فروشگاه را باز می‌کنیم
                                ShowStorePanel(price);
                            });
                        }
                    }
                );
            }
            else
            {
                // پول کلاینت از همون اول کمه، مستقیم پنل فروشگاه رو باز کن
                ShowStorePanel(price);
            }
        }
    }

    // این متد جایگزین ShowShortagePanel قبلی شد
    private void ShowStorePanel(int requiredCash)
    {
        if (NotEnoughCurrencyManager.Instance != null)
        {
            // مستقیماً متد هندل کردن کش رو صدا می‌زنیم تا فقط پنل "برو به استور" باز شه
            NotEnoughCurrencyManager.Instance.HandleCashShortage(
                requiredCash,
                onGoToStoreClicked: () =>
                {
                    // اگر پنل آواتارها خودش با HandleCashShortage بسته نمیشه، می‌تونی اینجا دستیش ببندی
                    // مثال: AvatarSelectionPanelUI.Instance.Close();
                }
            );
        }
        else
        {
            GameLog.LogWarning("[AvatarItem] NotEnoughCurrencyManager is missing from the scene!");
        }
    }

    public void RefreshUI()
    {
        bool isOwned = AvatarManager.Instance.IsOwned(AvatarKey) || price <= 0;
        bool isCurrent = (AvatarKey == ProfileManager.CurrentAvatarKey);

        BuyButton.gameObject.SetActive(false);
        TextInAppPrice.gameObject.SetActive(false);
        if (CashICON != null) CashICON.gameObject.SetActive(false);
        ChooseImage.SetActive(false);
        AlreadyChosen.SetActive(false);

        if (!isOwned)
        {
            BuyButton.gameObject.SetActive(true);
            BuyButton.interactable = true;
            TextInAppPrice.gameObject.SetActive(true);
            TextInAppPrice.text = price.ToString();
            if (CashICON != null) CashICON.gameObject.SetActive(true);
        }
        else if (isCurrent)
        {
            AlreadyChosen.SetActive(true);
        }
        else
        {
            ChooseImage.SetActive(true);
        }
    }

    void OnEnable()
    {
        RefreshUI();
    }
}
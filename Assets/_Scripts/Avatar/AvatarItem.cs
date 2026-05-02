using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using Tetra;
using Tetra.Data;

public class AvatarItem : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Image AvatarImage;
    [SerializeField] private Image ProfileIMG2ndBG;
    [SerializeField] private Button BuyButton;
    [SerializeField] private TMP_Text TextInAppPrice;
    [SerializeField] private Image CoinICON;
    [SerializeField] private GameObject ChooseImage;
    [SerializeField] private GameObject AlreadyChosen;

    public string AvatarKey { get; private set; }
    private int price;
    private string currencyType;
    private bool isOwned;
    private Action<AvatarItem> onSelectCallback;

    public void Setup(string key, Sprite sprite, int avatarPrice, string currency, Action<AvatarItem> onSelect)
    {
        AvatarKey = key;
        price = avatarPrice;
        currencyType = currency;
        onSelectCallback = onSelect;
        AvatarImage.sprite = sprite;

        CheckOwnership();
        
        BuyButton.onClick.RemoveAllListeners();
        BuyButton.onClick.AddListener(OnBuyOrSelect);
        
        RefreshUI();
    }

    void CheckOwnership()
    {
        isOwned = TetraServer.ClientFlexData["Avatars"][AvatarKey].asBoolDef(false);
    }

    void OnBuyOrSelect()
    {
        if (isOwned)
        {
            onSelectCallback?.Invoke(this);
        }
        else
        {
            TryBuyAvatar();
        }
    }

    void TryBuyAvatar()
    {
        bool hasEnough = currencyType == "Coin" ? 
            CurrencyManager.Coin >= price : 
            CurrencyManager.Cash >= price;

        if (hasEnough)
        {
            // اینجا باید RPC به سرور بزنی
            isOwned = true;
            TetraServer.ClientFlexData["Avatars"][AvatarKey].asBool = true;
            RefreshUI();
            onSelectCallback?.Invoke(this);
        }
        else
        {
            Debug.LogWarning($"Not enough {currencyType}!");
        }
    }

    public void RefreshUI()
    {
        bool isCurrent = AvatarKey == ProfileManager.CurrentAvatarKey;

        ChooseImage.SetActive(false);
        AlreadyChosen.SetActive(false);
        BuyButton.gameObject.SetActive(false);
        TextInAppPrice.gameObject.SetActive(false);
        CoinICON.gameObject.SetActive(false);

        if (!isOwned)
        {
            BuyButton.gameObject.SetActive(true);
            TextInAppPrice.gameObject.SetActive(true);
            TextInAppPrice.text = price.ToString();
            CoinICON.gameObject.SetActive(true);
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

    public void SetSelected(bool isSelected)
    {
        if (!isOwned) return;
        
        ChooseImage.SetActive(!isSelected);
        AlreadyChosen.SetActive(isSelected);
    }
}
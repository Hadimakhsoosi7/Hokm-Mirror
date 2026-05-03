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
        if (AvatarManager.Instance.IsOwned(AvatarKey))
        {
            onSelectCallback?.Invoke(this);
            RefreshUI(); 
        }
        else
        {
            BuyButton.interactable = false;
            AvatarManager.Instance.BuyAvatar(AvatarKey);
        }
    }

    public void RefreshUI()
    {
        bool isOwned = AvatarManager.Instance.IsOwned(AvatarKey);
        bool isCurrent = (AvatarKey == ProfileManager.CurrentAvatarKey);

        BuyButton.gameObject.SetActive(false);
        TextInAppPrice.gameObject.SetActive(false);
        CoinICON.gameObject.SetActive(false);
        ChooseImage.SetActive(false);
        AlreadyChosen.SetActive(false);

        if (!isOwned)
        {
            BuyButton.gameObject.SetActive(true);
            BuyButton.interactable = true;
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

    void OnEnable()
    {
        RefreshUI();
    }
}
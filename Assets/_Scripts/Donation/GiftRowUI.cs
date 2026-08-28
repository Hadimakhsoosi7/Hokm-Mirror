using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using System;

public class GiftRowUI : MonoBehaviour
{
    [SerializeField] private RTLTextMeshPro senderNameText;
    [SerializeField] private RTLTextMeshPro amountText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private Button btnCollect;

    [Header("Profile Button")]
    [SerializeField] private Button btnOpenProfile; // 🟢 دکمه کلیک روی ردیف یا آواتار

    private string giftId;
    private string senderId;
    private Action<GiftRowUI, string> onCollectCallback;

    public void Setup(string id, string sId, string senderName, int amount, Sprite avatarSprite, Action<GiftRowUI, string> onCollect)
    {
        giftId = id;
        senderId = sId;
        senderNameText.text = senderName;
        amountText.text = amount.ToString("N0");

        if (avatarSprite != null) avatarImage.sprite = avatarSprite;

        onCollectCallback = onCollect;

        btnCollect.onClick.RemoveAllListeners();
        btnCollect.onClick.AddListener(OnCollectClicked);

        if (btnOpenProfile != null)
        {
            btnOpenProfile.onClick.RemoveAllListeners();
            btnOpenProfile.onClick.AddListener(OnProfileClicked);
        }
    }

    private void OnCollectClicked()
    {
        btnCollect.interactable = false;
        onCollectCallback?.Invoke(this, giftId);
    }

    private void OnProfileClicked()
    {
        if (!string.IsNullOrEmpty(senderId) && ProfilePanelUI.Instance != null)
        {
            ProfilePanelUI.Instance.OpenProfileFromNetwork(senderId);
        }
    }
}
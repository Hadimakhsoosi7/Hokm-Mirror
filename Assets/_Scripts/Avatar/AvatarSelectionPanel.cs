using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class AvatarSelectionPanel : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Avatar Grid")]
    [SerializeField] private Transform avatarsContainer;
    [SerializeField] private AvatarItem avatarItemPrefab;

    [Header("Database")]
    [SerializeField] private AvatarDatabase avatarDatabase;

    private List<AvatarItem> avatarItems = new List<AvatarItem>();

    void Start()
    {
        panel.SetActive(false);
        closeButton.onClick.AddListener(() => panel.SetActive(false));
        
        CreateAvatarButtons();
    }

    void CreateAvatarButtons()
    {
        foreach (Transform child in avatarsContainer)
        {
            Destroy(child.gameObject);
        }
        avatarItems.Clear();

        foreach (var avatar in avatarDatabase.Avatars)
        {
            AvatarItem item = Instantiate(avatarItemPrefab, avatarsContainer);
            item.Setup(avatar.key, avatar.sprite, 500, "Coin", OnAvatarClicked);
            avatarItems.Add(item);
        }
    }

    void OnEnable()
    {
        RefreshAllItems();
    }

    void RefreshAllItems()
    {
        foreach (var item in avatarItems)
        {
            item.RefreshUI();
        }
    }

    void OnAvatarClicked(AvatarItem clickedItem)
    {
        ProfileManager.SetAvatar(clickedItem.AvatarKey);
        RefreshAllItems();
    }
}
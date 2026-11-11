using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Tetra;
using Newtonsoft.Json;

public class AvatarSelectionPanel : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;
    [SerializeField] private Transform avatarsContainer;
    [SerializeField] private AvatarItem avatarItemPrefab;
    [SerializeField] private AvatarDatabase avatarDatabase;

    private List<AvatarItem> avatarItems = new List<AvatarItem>();

    void Start()
    {
        closeButton.onClick.AddListener(() => ClosePanelWithAnimation(panel));

        if (AvatarManager.Instance != null)
            AvatarManager.Instance.OnAvatarPurchased += HandleAvatarPurchased;
    }

    void OnDestroy()
    {
        if (AvatarManager.Instance != null)
            AvatarManager.Instance.OnAvatarPurchased -= HandleAvatarPurchased;
    }

    void OnEnable()
    {
        LoadPricesAndPrepare();
    }

    private void LoadPricesAndPrepare()
    {
        Entity avatarEntity = TetraServer.EntityManager.GetEntity(ServerEntities.Avatar, ServerEntities.Manager);

        if (avatarEntity == null)
        {
            CreateAvatarButtons(new Dictionary<string, int>());
            return;
        }

        avatarEntity.Update(() =>
        {
            string jsonPrices = avatarEntity["Prices"].AsString;
            Dictionary<string, int> pricesDict = new Dictionary<string, int>();

            if (!string.IsNullOrEmpty(jsonPrices))
            {
                try
                {
                    pricesDict = JsonConvert.DeserializeObject<Dictionary<string, int>>(jsonPrices);
                }
                catch
                {
                    pricesDict = new Dictionary<string, int>();
                }
            }

            CreateAvatarButtons(pricesDict);
        });
    }

    private void HandleAvatarPurchased(string key)
    {
        RefreshAllItems();
    }

    void CreateAvatarButtons(Dictionary<string, int> prices)
    {
        foreach (Transform child in avatarsContainer) Destroy(child.gameObject);
        avatarItems.Clear();

        foreach (var avatar in avatarDatabase.Avatars)
        {
            AvatarItem item = Instantiate(avatarItemPrefab, avatarsContainer);

            int price = 1000;
            if (prices != null && prices.ContainsKey(avatar.key))
            {
                price = prices[avatar.key];
            }

            item.Setup(avatar.key, avatar.sprite, price, OnAvatarSelected);
            avatarItems.Add(item);
        }

        RefreshAllItems();
    }

    public void RefreshAllItems()
    {
        foreach (var item in avatarItems)
        {
            if (item != null) item.RefreshUI();
        }
    }

    void OnAvatarSelected(AvatarItem clickedItem)
    {
        ProfileManager.SetAvatar(clickedItem.AvatarKey);
        RefreshAllItems();
    }

    private void ClosePanelWithAnimation(GameObject targetPanel)
    {
        if (targetPanel == null) return;

        AutoPanelAnimator animator = targetPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
        {
            animator.ClosePanel();
        }
        else
        {
            AutoPanelAnimator.ClosePopup(targetPanel);
        }
    }
}
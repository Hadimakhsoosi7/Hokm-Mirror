using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;

public class AvatarManager : MonoBehaviour
{
    public static AvatarManager Instance { get; private set; }

    [Header("Settings")]
    [SerializeField] private AvatarDatabase database;

    private const string ENTITY_NAME = "Avatar";
    private const string ENTITY_GROUP = "Manager";

    public event Action<string> OnAvatarPurchased;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (TetraServer.IsOnline)
        {
            CheckAndGiveDefaultAvatars();
        }
        else
        {
            TetraServer.OnLoginToServer += OnLoginSuccess;
        }
    }

    private void OnDestroy()
    {
        TetraServer.OnLoginToServer -= OnLoginSuccess;
    }

    private void OnLoginSuccess()
    {
        CheckAndGiveDefaultAvatars();
    }

    public void CheckAndGiveDefaultAvatars()
    {
        string ownedStr = TetraServer.ClientFlexData["Inventory"]["Owned"].asStringDef("");

        if (string.IsNullOrEmpty(ownedStr))
        {
            Entity avatarEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

            avatarEntity.RPC("InitializeDefaultAvatars", (RPCCallBack cb) =>
            {
                if (cb.Success && cb.Value == "Success")
                {
                    TetraServer.ClientFlexData["Inventory"]["Owned"].asString = "Avatar01,Avatar02,Avatar03,Avatar04";
                }
            });
        }
    }

    public bool IsOwned(string avatarKey)
    {
        string ownedStr = TetraServer.ClientFlexData["Inventory"]["Owned"].asStringDef("");
        var ownedList = ownedStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        return ownedList.Contains(avatarKey);
    }

    public void BuyAvatar(string avatarKey, Action onSuccess = null, Action<string> onError = null)
    {
        if (IsOwned(avatarKey)) return;

        Entity avatarEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        avatarEntity.RPC("BuyAvatar", (RPCCallBack cb) =>
        {
            if (cb.Success && cb.Value == "Success")
            {
                string ownedStr = TetraServer.ClientFlexData["Inventory"]["Owned"].asStringDef("");

                if (string.IsNullOrEmpty(ownedStr))
                    TetraServer.ClientFlexData["Inventory"]["Owned"].asString = avatarKey;
                else if (!ownedStr.Contains(avatarKey))
                    TetraServer.ClientFlexData["Inventory"]["Owned"].asString += "," + avatarKey;

                OnAvatarPurchased?.Invoke(avatarKey);
                CurrencyManager.Refresh();

                onSuccess?.Invoke();
            }
            else
            {
                onError?.Invoke(cb.Value);
            }
        }, avatarKey);
    }

    public Sprite GetAvatarSprite(string key) => database.GetSprite(key);

    public List<AvatarDatabase.AvatarEntry> GetAllAvatars() => database.Avatars;
}
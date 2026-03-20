using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProfileManager
{
    public static event Action<string> OnNicknameChanged;
    public static event Action<string> OnAvatarChanged;

    public static bool IsInitialized { get; private set; } = false;

    private const string AVATAR_CATEGORY = "Avatar";
    private const string SELECTED_AVATAR_KEY = "SelectedAvatar";

    public static string Nickname => TetraServer.Nickname;

    public static string CurrentAvatarKey
    {
        get
        {
            if (TetraServer.ClientFlexData.Exist($"{AVATAR_CATEGORY}.{SELECTED_AVATAR_KEY}"))
                return TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString;
            return string.Empty;
        }
    }

    public static void Initialize(string defaultNickname = "Player", string defaultAvatarKey = "Avatar01")
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            if (string.IsNullOrEmpty(TetraServer.Nickname))
                TetraServer.Nickname = defaultNickname;

            if (!TetraServer.ClientFlexData.Exist($"{AVATAR_CATEGORY}.{SELECTED_AVATAR_KEY}"))
                SetAvatar(defaultAvatarKey);

            IsInitialized = true;
            OnNicknameChanged?.Invoke(Nickname);
            OnAvatarChanged?.Invoke(CurrentAvatarKey);
            Debug.Log($"[ProfileManager] Initialized → Name: {Nickname}, Avatar: {CurrentAvatarKey}");
        });
    }

    public static void SetNickname(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            Debug.LogWarning("[ProfileManager] Nickname cannot be empty!");
            return;
        }

        TetraServer.Nickname = newName;
        OnNicknameChanged?.Invoke(newName);
        Debug.Log($"[ProfileManager] Nickname → {newName}");
    }

    public static void SetAvatar(string avatarKey)
    {
        if (string.IsNullOrEmpty(avatarKey))
        {
            Debug.LogWarning("[ProfileManager] Avatar key cannot be empty!");
            return;
        }

        string previousKey = CurrentAvatarKey;
        if (!string.IsNullOrEmpty(previousKey) && previousKey != avatarKey)
            TetraServer.ClientFlexData[AVATAR_CATEGORY][previousKey].asBool = false;

        TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool = true;
        TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = avatarKey;

        SyncClientData();

        FlexData serverAvatar = new FlexData();
        serverAvatar[avatarKey].asBool = true;
        TetraServer.SetAvatar(serverAvatar);

        OnAvatarChanged?.Invoke(avatarKey);
        Debug.Log($"[ProfileManager] Avatar → {avatarKey}");
    }

    public static bool HasAvatar(string avatarKey)
    {
        if (TetraServer.ClientFlexData.Exist($"{AVATAR_CATEGORY}.{avatarKey}"))
            return TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool;
        return false;
    }

    public static void UnlockAvatar(string avatarKey)
    {
        TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool = true;
        SyncClientData();
        Debug.Log($"[ProfileManager] Unlocked → {avatarKey}");
    }

    public static void LockAvatar(string avatarKey)
    {
        if (CurrentAvatarKey == avatarKey)
        {
            Debug.LogWarning($"[ProfileManager] Can't lock currently selected avatar: {avatarKey}");
            return;
        }

        TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool = false;
        SyncClientData();
        Debug.Log($"[ProfileManager] Locked → {avatarKey}");
    }

    private static void SyncClientData()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log("[ProfileManager] ClientFlexData Synced");
        });
    }
}

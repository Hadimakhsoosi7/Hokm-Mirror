using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProfileManager
{
    public static event Action<string> OnNicknameChanged;
    public static event Action<string> OnAvatarChanged;

    private const string AVATAR_CATEGORY = "Avatar";
    private const string SELECTED_AVATAR_KEY = "SelectedAvatar";

    // ✅ مورد ۴: محدودیت Nickname
    private const int NICKNAME_MIN_LENGTH = 2;
    private const int NICKNAME_MAX_LENGTH = 20;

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

            OnNicknameChanged?.Invoke(Nickname);
            OnAvatarChanged?.Invoke(CurrentAvatarKey);
            Debug.Log($"[ProfileManager] Initialized → Name: {Nickname}, Avatar: {CurrentAvatarKey}");
        });
    }

    // ✅ مورد ۴: ولیدیشن Nickname
    public static void SetNickname(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            Debug.LogWarning("[ProfileManager] Nickname cannot be empty!");
            return;
        }

        newName = newName.Trim();

        if (newName.Length < NICKNAME_MIN_LENGTH || newName.Length > NICKNAME_MAX_LENGTH)
        {
            Debug.LogWarning($"[ProfileManager] Nickname must be {NICKNAME_MIN_LENGTH}-{NICKNAME_MAX_LENGTH} characters! Got: {newName.Length}");
            return;
        }

        TetraServer.Nickname = newName;
        OnNicknameChanged?.Invoke(newName);
        Debug.Log($"[ProfileManager] Nickname → {newName}");
    }

    // ✅ مورد ۲: رفع دوبار Sync
    public static void SetAvatar(string avatarKey)
    {
        if (string.IsNullOrEmpty(avatarKey))
        {
            Debug.LogWarning("[ProfileManager] Avatar key cannot be empty!");
            return;
        }

        // مرحله ۱: بروزرسانی لوکال
        string previousKey = CurrentAvatarKey;
        if (!string.IsNullOrEmpty(previousKey) && previousKey != avatarKey)
            TetraServer.ClientFlexData[AVATAR_CATEGORY][previousKey].asBool = false;

        TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool = true;
        TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = avatarKey;

        // مرحله ۲: ارسال به سرور
        FlexData serverAvatar = new FlexData();
        serverAvatar[avatarKey].asBool = true;
        TetraServer.SetAvatar(serverAvatar);

        // مرحله ۳: Sync لوکال FlexData (فقط یکبار)
        SyncClientData();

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

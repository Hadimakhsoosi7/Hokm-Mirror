using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ProfileManager
{
    public static event Action<string> OnNicknameChanged;
    public static event Action<string> OnAvatarChanged;

    private const string AVATAR_CATEGORY = "Avatar";
    private const string SELECTED_AVATAR_KEY = "SelectedAvatar";
    
    private const string INVENTORY_CATEGORY = "Inventory";
    private const string OWNED_KEY = "Owned";

    private const int NICKNAME_MIN_LENGTH = 2;
    private const int NICKNAME_MAX_LENGTH = 20;

    public static string Nickname => TetraServer.Nickname;

    public static string CurrentAvatarKey
    {
        get
        {
            return TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asStringDef("Avatar01");
        }
    }

    public static void Initialize(string defaultNickname = "Player", string defaultAvatarKey = "Avatar01")
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            string savedAvatar = TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString;

            if (string.IsNullOrEmpty(savedAvatar))
            {
                Debug.Log("[ProfileManager] No saved avatar found, setting default.");
                TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = defaultAvatarKey;
            }

            if (string.IsNullOrEmpty(TetraServer.Nickname))
                TetraServer.Nickname = defaultNickname;

            OnNicknameChanged?.Invoke(Nickname);
            OnAvatarChanged?.Invoke(CurrentAvatarKey);

            Debug.Log($"[ProfileManager] Initialized successfully. Current Avatar: {CurrentAvatarKey}");
        });
    }

    public static void SetNickname(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        newName = newName.Trim();

        if (newName.Length < NICKNAME_MIN_LENGTH || newName.Length > NICKNAME_MAX_LENGTH) return;

        TetraServer.Nickname = newName;
        OnNicknameChanged?.Invoke(newName);
    }

    public static void SetAvatar(string avatarKey)
    {
        if (string.IsNullOrEmpty(avatarKey)) return;

        if (!HasAvatar(avatarKey))
        {
            Debug.LogWarning($"[ProfileManager] User does not own {avatarKey}");
            return;
        }

        // ۱. اول آواتار جدید را در دیتای شخصی (Client) خودمان ذخیره می‌کنیم
        TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = avatarKey;

        // ۲. حالا پکیج کامل (آواتار جدید + تروفی فعلی + اکس‌پی فعلی) را می‌سازیم و می‌فرستیم
        SyncPublicProfile();

        OnAvatarChanged?.Invoke(avatarKey);

        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log($"[ProfileManager] Avatar Synced and Saved: {avatarKey}");
        });
    }

    public static bool HasAvatar(string avatarKey)
    {
        if (avatarKey == "Avatar01" || avatarKey == "avatar_01") return true;

        string ownedAvatars = TetraServer.ClientFlexData[INVENTORY_CATEGORY][OWNED_KEY].asStringDef("");
        
        var ownedList = ownedAvatars.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (ownedList.Any(x => x.Equals(avatarKey, StringComparison.OrdinalIgnoreCase))) return true;

        if (TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool) return true;

        return false;
    }

    public static void UnlockAvatar(string avatarKey)
    {
        TetraServer.ClientFlexData[AVATAR_CATEGORY][avatarKey].asBool = true;
        SyncClientData();
        Debug.Log($"[ProfileManager] Unlocked → {avatarKey}");
    }

    private static void SyncClientData()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            Debug.Log("[ProfileManager] ClientFlexData Synced");
        });
    }

    public static void SyncPublicProfile()
    {
        try
        {
            FlexData publicData = new FlexData();

            // ۱. دسته‌بندی اطلاعات ظاهری (آواتار)
            publicData["Appearance"]["Selected"].asString = CurrentAvatarKey;

            // ۲. دسته‌بندی اطلاعات پیشرفت و آمار (تروفی و اکس‌پی)
            publicData["Stats"]["Trophy"].asInt = ProgressManager.Trophy;
            publicData["Stats"]["XP"].asInt = ProgressManager.XP;

            // کل این پکیجِ ساختاریافته را به عنوان دیتای عمومی می‌فرستیم
            TetraServer.SetAvatar(publicData);
        }
        catch (Exception e)
        {
            Debug.Log($"Tetra SetAvatar internal call failed: {e.Message}");
        }
    }
}
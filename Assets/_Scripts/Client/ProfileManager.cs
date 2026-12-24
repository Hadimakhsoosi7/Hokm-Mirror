using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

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
                GameLog.Log("[ProfileManager] No saved avatar found, setting default.");
                TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = defaultAvatarKey;
            }

            if (string.IsNullOrEmpty(TetraServer.Nickname))
                TetraServer.Nickname = defaultNickname;

            OnNicknameChanged?.Invoke(Nickname);
            OnAvatarChanged?.Invoke(CurrentAvatarKey);

            SyncPublicProfile();

            ProgressManager.OnXpChanged -= HandleProgressChanged;
            ProgressManager.OnXpChanged += HandleProgressChanged;

            ProgressManager.OnTrophyChanged -= HandleProgressChanged;
            ProgressManager.OnTrophyChanged += HandleProgressChanged;

            GameLog.Log($"[ProfileManager] Initialized successfully. Current Avatar: {CurrentAvatarKey}");
        });
    }

    private static void HandleProgressChanged(int newValue)
    {
        SyncPublicProfile();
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
            GameLog.LogWarning($"[ProfileManager] User does not own {avatarKey}");
            return;
        }

        TetraServer.ClientFlexData[AVATAR_CATEGORY][SELECTED_AVATAR_KEY].asString = avatarKey;
        SyncPublicProfile();
        OnAvatarChanged?.Invoke(avatarKey);

        TetraServer.CheckSyncClientFlexData(() =>
        {
            GameLog.Log($"[ProfileManager] Avatar Synced and Saved: {avatarKey}");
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
        GameLog.Log($"[ProfileManager] Unlocked → {avatarKey}");
    }

    private static void SyncClientData()
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            GameLog.Log("[ProfileManager] ClientFlexData Synced");
        });
    }

    public static void SyncPublicProfile()
    {
        try
        {
            FlexData publicData = new FlexData();

            publicData["Appearance"]["Selected"].asString = CurrentAvatarKey;
            publicData["Stats"]["Trophy"].asInt = ProgressManager.Trophy;
            publicData["Stats"]["XP"].asInt = TetraServer.ProfileFlexData["Progress"]["XP"].asIntDef(0);
            int accountXp = TetraServer.ProfileFlexData["Progress"]["AccountXP"].asIntDef(-1);
            if (accountXp >= 0)
                publicData["Stats"]["AccountXP"].asInt = accountXp;
            publicData["Stats"]["TotalGames"].asInt = TetraServer.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);
            publicData["Stats"]["TotalWins"].asInt = TetraServer.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);

            TetraServer.SetAvatar(publicData);
        }
        catch (Exception e)
        {
            GameLog.Log($"Tetra SetAvatar internal call failed: {e.Message}");
        }
    }

    public static int? GetRemoteLevel(FlexData data)
    {
        int xp = GetRemoteXp(data, ProgressManager.XpField);
        if (xp >= 0)
            return ProgressManager.GetLevelFromTotalXP(xp);

        if (!ProgressManager.UsesAccountProgression)
            return ProgressManager.GetLegacyLevelFromTotalXP(0);

        int legacyXp = GetRemoteXp(data, "XP");
        return legacyXp >= 0 ? ProgressManager.GetLegacyLevelFromTotalXP(legacyXp) : (int?)null;
    }

    internal static int GetRemoteXp(FlexData data, string xpField)
    {
        int xp = data?["Progress"][xpField].asIntDef(-1) ?? -1;
        return xp >= 0 ? xp : data?["Stats"][xpField].asIntDef(-1) ?? -1;
    }

    public static void FetchUserProfileNetwork(string targetAccountId, Action<FlexData> onComplete)
    {
        Entity profileEntity = TetraServer.EntityManager.GetEntity(ServerEntities.Profile, ServerEntities.Manager);

        if (profileEntity == null)
        {
            Debug.LogError("[ProfileManager] Entity Manager>Profile not found!");
            onComplete?.Invoke(null);
            return;
        }

        profileEntity.RPC("GetWithPalaceLayoutV2", (callBack) =>
        {
            if (callBack.Success && !string.IsNullOrEmpty(callBack.Value))
            {
                try
                {
                    JObject jsonResult = JObject.Parse(callBack.Value);
                    FlexData responseData = FlexData.Parse(jsonResult);

                    if (responseData["success"].asBool)
                    {
                        onComplete?.Invoke(responseData);
                    }
                    else
                    {
                        GameLog.LogWarning("[ProfileManager] Failed to fetch profile.");
                        onComplete?.Invoke(null);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[ProfileManager] Parse Error: {e.Message}");
                    onComplete?.Invoke(null);
                }
            }
            else
            {
                Debug.LogError($"[ProfileManager] RPC Failed or empty. Error: {callBack.Error}");
                onComplete?.Invoke(null);
            }
        }, targetAccountId);
    }
}

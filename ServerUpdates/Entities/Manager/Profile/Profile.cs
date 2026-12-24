public class EntityCode
{
    [RPC]
    public void Get(RPCResponse response, User user, string accountId)
    {
        GetProfile(response, user, accountId, false);
    }

    [RPC]
    public void GetWithPalaceLayoutV2(RPCResponse response, User user, string accountId)
    {
        GetProfile(response, user, accountId, true);
    }

    private void GetProfile(RPCResponse response, User user, string accountId, bool palaceLayoutV2)
    {
        UserManager.Get(accountId, (targetUser) =>
        {
            var result = new FlexData();

            if (targetUser != null)
            {
                result["success"].asBool = true;
                result["user"]["id"].asString = targetUser.UniqueId;

                string customName = targetUser.ClientFlexData["Meta"]["Nickname"].asString;
                result["user"]["nickname"].asString = string.IsNullOrEmpty(customName) ? targetUser.Nickname : customName;

                result["user"]["day_old"].asInt = (int)(DateTime.UtcNow - targetUser.InstallDateTime).TotalDays;
                result["user"]["is_online"].asBool = targetUser.IsOnline;
                result["user"]["in_game"].asBool = targetUser.InGame;
                result["user"]["last_login"].asString = targetUser.LastLoginDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                result["user"]["phone_number"].asString = targetUser.PhoneNumber ?? "";
                result["user"]["is_verify_phone"].asBool = targetUser.IsVerifyPhoneNumber;

                result["user"]["profile"]["Progress"]["Trophy"].asInt =
                    targetUser.ProfileFlexData["Progress"]["Trophy"].asIntDef(0);

                int legacyXp = targetUser.ProfileFlexData["Progress"]["XP"].asIntDef(-1);
                if (legacyXp < 0)
                    legacyXp = targetUser.ProfileFlexData["Stats"]["XP"].asIntDef(-1);
                if (legacyXp >= 0)
                    result["user"]["profile"]["Progress"]["XP"].asInt = legacyXp;

                int accountXp = targetUser.ProfileFlexData["Progress"]["AccountXP"].asIntDef(-1);
                if (accountXp >= 0)
                    result["user"]["profile"]["Progress"]["AccountXP"].asInt = accountXp;

                result["user"]["profile"]["Stats"]["TotalGames"].asInt =
                    targetUser.ProfileFlexData["Stats"]["TotalGames"].asIntDef(0);

                result["user"]["profile"]["Stats"]["TotalWins"].asInt =
                    targetUser.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);

                string realAvatar =
                    targetUser.ClientFlexData["Avatar"]["SelectedAvatar"].asString;

                if (string.IsNullOrEmpty(realAvatar))
                {
                    realAvatar =
                        targetUser.ProfileFlexData["Appearance"]["Selected"].asString;
                }

                result["user"]["profile"]["Appearance"]["Selected"].asString =
                    string.IsNullOrEmpty(realAvatar) ? "Avatar01" : realAvatar;

                string selectedBanner =
                    targetUser.ClientFlexData["Cosmetics"]["Equipped"]["Banner"].asString;

                string selectedFrame =
                    targetUser.ClientFlexData["Cosmetics"]["Equipped"]["Frame"].asString;

                string selectedNameColor =
                    targetUser.ClientFlexData["Cosmetics"]["Equipped"]["NameColor"].asString;

                result["user"]["profile"]["Appearance"]["Banner"].asString =
                    string.IsNullOrEmpty(selectedBanner)
                        ? "banner_default"
                        : selectedBanner;

                result["user"]["profile"]["Appearance"]["Frame"].asString =
                    string.IsNullOrEmpty(selectedFrame)
                        ? "frame_default"
                        : selectedFrame;

                result["user"]["profile"]["Appearance"]["NameColor"].asString =
                    string.IsNullOrEmpty(selectedNameColor)
                        ? "namecolor_default"
                        : selectedNameColor;

                result["user"]["profile"]["GoldenPath"]["IsPremium"].asInt =
                    targetUser.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0);

                var socialData = targetUser.ProfileFlexData["SocialMedia"];

                result["user"]["profile"]["SocialMedia"]["Telegram"].asString =
                    socialData["Telegram"].asStringDef("");

                result["user"]["profile"]["SocialMedia"]["Instagram"].asString =
                    socialData["Instagram"].asStringDef("");

                result["user"]["profile"]["SocialMedia"]["Rubika"].asString =
                    socialData["Rubika"].asStringDef("");

                var targetBadgesJObj =
                    targetUser.ProfileFlexData["Badges"].ToJObject();

                if (targetBadgesJObj != null)
                {
                    foreach (var badge in targetBadgesJObj)
                    {
                        int badgeCount =
                            badge.Value != null ? badge.Value.Value<int>() : 0;

                        result["user"]["profile"]["Badges"][badge.Key].asInt =
                            badgeCount;
                    }
                }

                var payload = result.ToJObject();
                try
                {
                    var streak = targetUser.GetEntity("DailyWinStreak", "Manager")
                        .Invoke("ReadState", new object[] { targetUser }) as Newtonsoft.Json.Linq.JObject;
                    if (streak != null)
                        payload["user"]["profile"]["Stats"]["DailyWinStreak"] = (int)streak["Count"];
                }
                catch (Exception error)
                {
                    Debug.Log("Profile streak unavailable: " + error.GetType().Name);
                }
                try
                {
                    var inventory = targetUser.GetEntity("GachaInventory", "Manager");
                    if (inventory != null)
                    {
                        var palace = inventory.Invoke(palaceLayoutV2 ? "GetProfilePalaceV2" : "GetProfilePalace", new object[] { targetUser })
                            as Newtonsoft.Json.Linq.JObject;
                        if (palace != null)
                            payload["user"]["profile"]["Palace"] = palace;
                    }
                }
                catch (Exception error)
                {
                    Debug.Log("Profile palace unavailable: " + error.GetType().Name);
                }

                payload["user"]["profile"]["Stats"]["PalaceCompletionPercent"] =
                    targetUser.ProfileFlexData["Stats"]["PalaceCompletionPercent"].asIntDef(0);

                response.Echo(payload);
            }
            else
            {
                result["success"].asBool = false;
                result["error_code"].asInt = 404;
                result["error_message"].asString = "کاربر پیدا نشد.";

                response.Echo(result);
            }
        });
    }
}

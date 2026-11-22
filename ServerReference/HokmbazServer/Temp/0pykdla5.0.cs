using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "RuntimeEvents.UserActivity"
public class UserActivity
{
    public static bool IsFreeVoiceEventActive = false;

    public void OnUserOnline(User user)
    {
        

        ApplyFreeVoiceEvent(user);
        

        // AutoFixTrophies(user);
    }

    private void ApplyFreeVoiceEvent(User user)
    {
        int eventStatus = IsFreeVoiceEventActive ? 1 : 0;

        if (user.ClientFlexData["Events"] == null)
        {
            user.ClientFlexData["Events"] = new FlexData();
        }

        user.ClientFlexData["Events"]["FreeVoiceChat"].asInt =
            eventStatus;
    }

    

    private void AutoFixTrophies(User user)
    {
        try
        {
            string fixFlag = "IsTrophyFixed_V5";

            if (user.ProfileFlexData["Meta"] == null)
            {
                user.ProfileFlexData["Meta"] =
                    new FlexData();
            }

            if (
                user.ProfileFlexData["Meta"][fixFlag]
                    .asBoolDef(false)
            )
            {
                return;
            }

            string targetLeaderboardId =
                "monthly_1405-05";

            CustomLeaderboardManager.Get(
                targetLeaderboardId,
                (CustomLeaderboard leaderboard) =>
                {
                    if (leaderboard == null)
                    {
                        return;
                    }

                    leaderboard.TopList(
                        20000,
                        (rows) =>
                        {
                            if (rows == null)
                            {
                                return;
                            }

                            foreach (var row in rows)
                            {
                                if (row.entityId != user.Id)
                                {
                                    continue;
                                }

                                int oldTrophies =
                                    Convert.ToInt32(row.score);

                                if (
                                    user.ProfileFlexData["Progress"]
                                    == null
                                )
                                {
                                    user.ProfileFlexData["Progress"] =
                                        new FlexData();
                                }

                                int currentTrophies =
                                    user.ProfileFlexData["Progress"]
                                        ["Trophy"]
                                        .asIntDef(0);

                                if (
                                    oldTrophies >
                                    currentTrophies
                                )
                                {
                                    user.ProfileFlexData["Progress"]
                                        ["Trophy"].asInt =
                                        oldTrophies;
                                }

                                user.ProfileFlexData["Meta"]
                                    [fixFlag].asBool = true;

                                break;
                            }
                        }
                    );
                }
            );
        }
        catch (Exception ex)
        {
            Debug.Log(
                "Error in AutoFixTrophies: " +
                ex.Message
            );
        }
    }

    public void OnUserOffline(User user)
    {
        // Debug.Log("OnUserOffline " + user.Nickname);
    }

    public void OnRegisterNewUser(User user)
    {
        // Debug.Log("OnRegisterNewUser " + user.Nickname);
    }
}
}
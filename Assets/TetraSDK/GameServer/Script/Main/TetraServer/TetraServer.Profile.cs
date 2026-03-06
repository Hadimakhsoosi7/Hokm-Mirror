using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class AccountProfile
        {
            public bool Owner { get; set; }

            public string Nickname { get; private set; }
            public string Avatar { get; private set; }
            public string UniqueId { get; private set; }
            public bool IsOnline { get; set; }
            public bool InGame { get; set; }
            public FriendState FriendState { get; set; }
            public FlexData FlexData { get; private set; }

            private JObject Resource;
            public ClanInfo ClanInfo { get; private set; }

            public static void Get(string AccountId, Action<AccountProfile> OnResult, Action<string> OnError, GameObject Target = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Profile.Get", Input,
                    (ResponseClass Response) =>
                    {
                        if (OnResult != null)
                        {
                            AccountProfile p = Pars((JObject)Response.result["ProfileData"]);
                            p.Owner = (bool)Response.result["Owner"];

                            if (p.Owner)
                                p.FlexData = ProfileFlexData;

                            OnResult(p);
                        }
                    }
                    , Target);
            }

            public static AccountProfile Pars(JObject jO)
            {
                AccountProfile profile = new AccountProfile()
                {
                    Nickname = (string)jO["Nickname"],
                    Avatar = (string)jO["Avatar"],
                    IsOnline = (bool)jO["IsOnline"],
                    InGame = (bool)jO["InGame"],
                    UniqueId = (string)jO["UniqueId"],
                    FlexData = FlexData.Parse((JObject)jO["FlexData"]),
                    Resource = (JObject)jO["Resource"]
                };

                if (jO["ClanInfo"] != null )
                    profile.ClanInfo = ClanInfo.Parse((JObject)jO["ClanInfo"]);

                if (jO["FriendState"] != null)
                    profile.FriendState = (FriendState)(int)jO["FriendState"];

                return profile;
            }

            public float GetReource(string Name, float Alter = 0)
            {
                if (Resource.Property(Name) != null)
                {
                    return (float)Resource[Name];
                }
                else
                {
                    return Alter;
                }
            }

            public void Report(string Reason, Action OnSubmit = null, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["UniqueId"] = UniqueId;
                Input["Reason"] = Reason;
                Request("Report.Account", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnSubmit != null)
                        OnSubmit();
                }), Caller);
            }
        }
    }
}
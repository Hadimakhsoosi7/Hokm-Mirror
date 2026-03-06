using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class AccountInfo
        {
            public string AccountId { get; set; }

            public string UniqueId { get; set; }
            public bool IsOnline { get; set; }
            public string Nickname { get; set; }
            public FlexData Avatar { get; set; }
            public ClanInfo Clan { get; set; }

            private JObject Resource { get; set; }
            //public FlexData InfoFlexData { get; set; }

            public bool IsOwner
            {
                get
                {
                    return TetraServer.AccountId.Equals(AccountId);
                }
            }
            public AccountInfo(JObject Resource)
            {
                this.Resource = Resource;
            }


            public float GetResource(string Name, float Alter = 0)
            {
                if (Resource == null)
                    return Alter;

                if (Resource.Property(Name) != null)
                {
                    return (float)Resource[Name];
                }
                else
                {
                    return Alter;
                }
            }


            public static AccountInfo Parse(JObject jObject)
            {
                AccountInfo accountInfo = new AccountInfo((JObject)jObject["Resources"]);
                accountInfo.AccountId = (string)jObject["AccountId"];
                accountInfo.IsOnline = (bool)jObject["IsOnline"];
                accountInfo.Nickname = (string)jObject["Nickname"];

                try { accountInfo.Avatar = FlexData.Parse(JObject.Parse((string)jObject["Avatar"])); }
                catch { accountInfo.Avatar = new FlexData(); }


                if (jObject["UniqueId"] != null)
                    accountInfo.UniqueId = (string)jObject["UniqueId"];

                //if (jObject["InfoFlexData"].Type != JTokenType.Null)
                //    accountInfo.InfoFlexData = FlexData.Pars((JObject)jObject["InfoFlexData"]);
                //else
                //    accountInfo.InfoFlexData = new FlexData();

                return accountInfo;
            }
        }
    }
}
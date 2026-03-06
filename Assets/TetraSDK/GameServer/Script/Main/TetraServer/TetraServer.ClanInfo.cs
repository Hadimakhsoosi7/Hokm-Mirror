using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class ClanInfo
        {
            public string Name { get; set; }
            public string UniqueId { get; set; }
            public string ClanId { get; set; }
            public float TotalResourceValue { get; set; }
            public FlexData AvatarFlexData { get; set; }

            public Clan.AccessMode MemberAccess { get; set; }

            public static ClanInfo Parse(JObject jObject)
            {
                ClanInfo clanInfo = new ClanInfo();
                clanInfo.Name = (string)jObject["Name"];
                clanInfo.UniqueId = (string)jObject["UniqueId"];
                clanInfo.ClanId = (string)jObject["ClanId"];
                clanInfo.TotalResourceValue = (float)jObject["TotalResourceValue"];
                clanInfo.AvatarFlexData = FlexData.Parse(JObject.Parse((string)jObject["AvatarFlexData"]));
                if (jObject["MemberAccess"].Type == JTokenType.String)
                {
                    if (Enum.TryParse<Clan.AccessMode>((string)jObject["MemberAccess"], out Clan.AccessMode accessMode))
                        clanInfo.MemberAccess = accessMode;
                    else
                        clanInfo.MemberAccess = Clan.AccessMode.User;
                }
                else
                    clanInfo.MemberAccess = (Clan.AccessMode)(int)jObject["MemberAccess"];
                return clanInfo;
            }
        }
    }
}
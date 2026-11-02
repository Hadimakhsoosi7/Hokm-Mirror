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
                if (jObject == null) return null;
                ClanInfo clanInfo = new ClanInfo();
                clanInfo.Name = (string)jObject["Name"];
                clanInfo.UniqueId = (string)jObject["UniqueId"];
                clanInfo.ClanId = (string)jObject["ClanId"];
                clanInfo.TotalResourceValue = (float?)jObject["TotalResourceValue"] ?? 0;
                var avatarToken = jObject["AvatarFlexData"];
                var avatar = avatarToken as JObject;
                if (avatarToken != null && avatarToken.Type == JTokenType.String)
                {
                    try { avatar = JObject.Parse((string)avatarToken); }
                    catch (Newtonsoft.Json.JsonException) { }
                }
                clanInfo.AvatarFlexData = FlexData.Parse(avatar ?? new JObject());
                var memberAccess = jObject["MemberAccess"];
                if (memberAccess == null || memberAccess.Type == JTokenType.Null)
                    clanInfo.MemberAccess = Clan.AccessMode.User;
                else if (memberAccess.Type == JTokenType.String)
                {
                    if (Enum.TryParse<Clan.AccessMode>((string)jObject["MemberAccess"], out Clan.AccessMode accessMode))
                        clanInfo.MemberAccess = accessMode;
                    else
                        clanInfo.MemberAccess = Clan.AccessMode.User;
                }
                else
                    clanInfo.MemberAccess = (Clan.AccessMode)(int)memberAccess;
                return clanInfo;
            }
        }
    }
}

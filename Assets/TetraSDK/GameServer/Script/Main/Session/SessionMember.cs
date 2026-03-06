
using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;

namespace Tetra
{
    [Serializable()]
    public class SessionMember
    {
        public string Nickname { get; set; }
        public FlexData Avatar { get; set; }

        public int PlayerId { get; set; }

        public int TeamId { get; set; }

        public string AccountId { get; set; }

        public MemberType Type { get; set; }

        public FlexData InputFlexData { get; set; }
        public FlexData ClientFlexData { get; set; }
        public bool Left { get; set; }

        public bool Giveup { get; set; }

        public bool Owner { get; set; }

        private JObject Resource { get; set; }

        public float GetReource(string Name, float Alter = 0)
        {
            if (Resource == null)
                Resource = new JObject();

            if (Resource.Property(Name) != null)
            {
                return (float)Resource[Name];
            }
            else
            {
                return Alter;
            }
        }


        private JObject jObject;
        public SessionMember()
        {

        }
        public SessionMember(JObject jObject)
        {
            this.jObject = jObject;
            Nickname = (string)jObject["Nickname"];
            Avatar = FlexData.Parse((string)jObject["Avatar"]);

            PlayerId = (int)jObject["PlayerId"];
            TeamId = (int)jObject["TeamId"];
            AccountId = (string)jObject["AccountId"];
            Type = (MemberType)(int)jObject["Type"];
            if (jObject["FlexData"] != null)
                InputFlexData = FlexData.Parse((JObject)jObject["FlexData"]);
            else
                InputFlexData = new FlexData();

            Left = (bool)jObject["Left"];
            Giveup = (bool)jObject["Giveup"];
            Resource = (JObject)jObject["Resource"];
            Owner = TetraServer.AccountId.Equals(AccountId);
        }

        public TetraServer.AccountInfo AccountInfo
        {
            get
            {
                TetraServer.AccountInfo acc = new TetraServer.AccountInfo(Resource)
                {
                    Nickname = Nickname,
                    Avatar = Avatar,
                    AccountId = AccountId,
                };
                return acc;
            }
        }


    }


}

using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class Lobby
        {
            public delegate void ON_RECEIVED_MESSAGE(Member memeber, string message);
            public delegate void ON_MEMBER(Member memeber);
            public delegate void ON_SWITCH();

            public string Id { get; set; }
            public string UniqueId { get; set; }
            public string MatchName { get; set; }

            public event ON_RECEIVED_MESSAGE OnReceivedMessage;
            public event ON_MEMBER OnEnterMember;
            public event ON_MEMBER OnExitMember;
            public event ON_SWITCH OnSwitch;
            public List<Member> Members { get; set; }

            public Lobby()
            {
                Members = new List<Member>();
            }
            public void OnRecievedData( JObject data)
            {

                string type = (string)data["Type"];

                switch (type)
                {
                    case "Message":
                        {
                            string AccountId = (string)data["AccountId"];
                            string message = (string)data["Message"];
                            var member = Members.Find(i => i.AccountInfo.AccountId == AccountId);
                            if (member != null)
                            {
                                if (OnReceivedMessage != null)
                                    OnReceivedMessage(member, message);
                            }
                        }
                        break;
                    case "OnEnterMember":
                        {
                            Member member = Member.Parse((JObject)data["Member"]);
                            Members.Add(member);
                            if (OnEnterMember != null)
                                OnEnterMember(member);
                        }
                        break;
                    case "OnExitMember":
                        {
                            string accId = (string)data["AccountId"];
                            var member = Members.Find(i => i.AccountInfo.AccountId == accId);

                            if (member != null)
                            {
                                Members.Remove(member);

                                if (OnExitMember != null)
                                {
                                    OnExitMember(member);
                                }
                            }
                        }
                        break;
                }
            }
            public void SendMessage(string message)
            {
                JObject packet = new JObject();

                packet["type"] = "Lobby";
                packet["Data"] = new JObject();

                packet["Data"]["Type"] = "Message";
                packet["Data"]["Message"] = message;

                Send(packet.ToString(), true);
            }
            [System.Serializable()]
            public class Member
            {
                public FlexData InputFlexData { get; set; }
                public AccountInfo AccountInfo { get; set; }

                public static Member Parse(JObject jObject)
                {
                    Member memeber = new Member();
                    memeber.AccountInfo = AccountInfo.Parse(jObject);
                    memeber.InputFlexData = FlexData.Parse((JObject)jObject["FlexData"]);
                    return memeber;

                }
            }

            public static Lobby Parse(JObject jObject)
            {
                Lobby lobby = new Lobby();
                SetLobbyData(lobby, jObject);
                return lobby;
            }
            private static void SetLobbyData( Lobby lobby , JObject jObject)
            {
                lobby.Id = (string)jObject["Id"];
                lobby.UniqueId = (string)jObject["UniqueId"];
                lobby.MatchName = (string)jObject["MatchName"];
                lobby.Members = new List<Member>();

                foreach (JObject u in (JArray)jObject["Members"])
                    lobby.Members.Add(Member.Parse(u));
            }

            public void _OnSwitch(JObject jObject )
            {
                SetLobbyData(this, jObject);

                if (OnSwitch != null)
                    OnSwitch();
            }
        }
    }
}

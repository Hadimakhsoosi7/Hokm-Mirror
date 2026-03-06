using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using Tetra.Data;
using static UnityEngine.GraphicsBuffer;

namespace Tetra
{
    public partial class TetraServer
    {
        public class MemberInvited
        {
            public string Nickname { get; set; }
            public string AccountId { get; set; }
            public DateTime DateTime { get; set; }

            public static MemberInvited Parse(JObject jObject)
            {
                MemberInvited memberInvited = new MemberInvited();

                memberInvited.Nickname = (string)jObject["Nickname"];
                memberInvited.AccountId = (string)jObject["AccountId"];
                memberInvited.DateTime = (DateTime)jObject["DateTime"];

                return memberInvited;
            }
        }
        public static class Invite
        {
            public delegate void D_FriendInvited(MemberInvited memberInvited);
            public static event D_FriendInvited OnNewInvited;

            public static List<MemberInvited> InvitedMembers = new List<MemberInvited>();
            public static MemberInvited MyInviter { get; set; }
            public class SetInviteResult
            {
                public bool Success { get; set; }
                public string Message { get; set; }
            }
            public static void SetMyInviter(string InviterUniqueId, Action<SetInviteResult> reuslt = null, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Input["UniqueId"] = InviterUniqueId;
                Request("SetMyInviter", Input, (x) =>
                {

                    if (reuslt != null)
                    {
                        SetInviteResult setInviteResult = new SetInviteResult();
                        setInviteResult.Success = (bool)x.result["Success"];
                        setInviteResult.Message = (string)x.result["Message"];
                        reuslt(setInviteResult);
                    }

                }
                , Target);
            }

            public static void OnRecivedRawPacket(string type, JObject Data)
            {
                switch (type)
                {
                    case "OnInvitedUser":
                        MemberInvited memberInvited = MemberInvited.Parse((JObject)Data["Data"]);

                        InvitedMembers.Add(memberInvited);
                        if (OnNewInvited != null)
                            OnNewInvited(memberInvited);

                        break;
                    case "OnSetInviter":
                        MyInviter = MemberInvited.Parse((JObject)Data["Data"]);
                        break;
                }
            }
            public static void GenerateInviteLink(Action<GenerateInviteResponse> OnResult)
            {
                JObject Input = new JObject();
                Request("Invite.GenerateInviteLink", Input, (x) =>
                {

                    if (OnResult != null)
                    {
                        var setInviteResult = new GenerateInviteResponse();
                        setInviteResult.link = (string)x.result["data"]["link"];
                        OnResult(setInviteResult);
                    }
                }
                );
            }

            public class GenerateInviteResponse
            {
                public string link { get; set; }
            }
        }
    }
}
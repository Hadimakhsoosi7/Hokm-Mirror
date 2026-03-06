using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra.Data;
using UnityEngine;
using static Tetra.TetraServer.Clan;

namespace Tetra
{
    public partial class TetraServer
    {
        public class ClanResult
        {
            public string Name { get; set; }
            public string UniqueId { get; set; }
            public FlexData AvatarFlexData { get; set; }
            public FlexData ProfileFlexData { get; set; }

            public List<UserInClan> Users { get; set; }

            public double TotalResource { get; set; }

            public class UserInClan
            {
                public AccountInfo Account { get; set; }
                public Clan.AccessMode AccessMode { get; set; }

                public static UserInClan Parse(JObject jObject)
                {
                    UserInClan result = new UserInClan();

                    result.Account = AccountInfo.Parse((JObject)jObject["Account"]);
                    result.AccessMode = (Clan.AccessMode)(int)jObject["AccessMode"];

                    return result;
                }
            }
            public static ClanResult Parse(JObject jObject)
            {
                ClanResult result = new ClanResult();
                result.Name = (string)jObject["Name"];
                result.UniqueId = (string)jObject["UniqueId"];
                result.AvatarFlexData = FlexData.Parse((JObject)jObject["AvatarFlexData"]);
                result.ProfileFlexData = FlexData.Parse((JObject)jObject["ProfileFlexData"]);
                result.Users = new List<UserInClan>();

                foreach (JObject mem in jObject["Users"])
                {
                    result.Users.Add(UserInClan.Parse(mem));
                }
                return result;
            }
        }

        public static class Clan
        {
            public delegate void D_Clan();

            public delegate void D_UserInClan(MemeberInClan userInClan);
            public delegate void D_MessageInClan(MessageInClan messageInClan);
            public delegate void D_IsTyping(string AccountId, string Nickname);

            public static event D_Clan OnSetClan;
            public static event D_Clan OnUnsetClan;
            public static event D_Clan OnChangeBanTime;

            public static event D_MessageInClan OnEditMessage;
            public static event D_MessageInClan OnRemovedMessage;
            public static event D_MessageInClan OnAddMessage;
            public static event D_IsTyping OnIsTyping;

            public static event D_UserInClan OnUpdateUser;
            public static event D_UserInClan OnRemovedUser;
            public static event D_UserInClan OnAddUser;

            public static event D_Clan OnChangeClanInfo;

            public static bool Exist { get; set; }
            public static string Name { get; set; }
            public static string ClanId { get; set; }
            public static string UniqueId { get; set; }
            public static ClanType ClanType { get; set; }

            public static DateTime BanTime { get; set; }
            public static DateTime CreateDateTime { get; set; }
            public static double MinClanResourceValue { get; set; }
            public static double TotalResourceValue { get; set; }
            public static FlexData AvatarFlexData { get; set; }
            public static FlexData ProfileFlexData { get; set; }
            public static FlexData ClientFlexData { get; private set; }
            public static List<MessageInClan> Messages { get; set; }
            private static List<MessageInClan> CachedMessages { get; set; }
            public static List<MemeberInClan> Members { get; set; }

            public static MemeberInClan OwnerMemeber { get { return Exist ? Members.Where(i => i.AccountId == AccountId).FirstOrDefault() : null; } }


            public class MemeberInClan
            {

                public string AccountId { get; set; }
                public string Nickname { get; set; }
                public FlexData Avatar { get; set; }
                public bool IsOnline { get; set; }
                public bool InGame { get; set; }
                public AccessMode Access { get; set; }
                public JObject Resource { get; set; }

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

                public static MemeberInClan Parse(JObject jObject, AccountInfo Account = null)
                {
                    MemeberInClan userInClan = new MemeberInClan();

                    userInClan.AccountId = (string)jObject["AccountId"];
                    userInClan.Nickname = (string)jObject["Nickname"];
                    try
                    {
                        string avatar = (string)jObject["Avatar"];
                        if (avatar != null)
                            userInClan.Avatar = FlexData.Parse(JObject.Parse(avatar));
                        else
                            userInClan.Avatar = new FlexData();
                    }
                    catch
                    {
                        userInClan.Avatar = new FlexData();
                    }
                    userInClan.IsOnline = (bool)jObject["IsOnline"];
                    userInClan.InGame = (bool)jObject["InGame"];

                    userInClan.Resource = (JObject)jObject["Resource"];

                    userInClan.Access = (AccessMode)(int)jObject["Access"];

                    return userInClan;
                }
            }

            public class MessageInClan
            {
                public delegate void D_Message(MessageInClan memeberInClan);

                public SysMessageType SysMessageType { get; set; }
                public string Id { get; set; }
                public string FromAccountId { get; set; }
                private MemeberInClan memeberInClanDefulat;
                public MemeberInClan FromUser
                {
                    get
                    {
                        MemeberInClan memeberInClan = Clan.Members.Where(i => i.AccountId == FromAccountId).FirstOrDefault();
                        if (memeberInClan == null)
                        {
                            if (memeberInClanDefulat == null)
                            {
                                memeberInClanDefulat = new MemeberInClan();
                                memeberInClanDefulat.Resource = new JObject();
                                memeberInClanDefulat.Access = AccessMode.Exit;
                                memeberInClanDefulat.Nickname = "NONE";
                                memeberInClanDefulat.Avatar = "";
                                memeberInClanDefulat.AccountId = FromAccountId;
                            }

                            memeberInClan = memeberInClanDefulat;
                        }
                        return memeberInClan;
                    }
                }
                public string Nickname { get; set; }
                public FlexData Avatar
                {
                    get
                    {
                        var fU = FromUser;
                        if (fU != null)
                            return fU.Avatar;
                        else
                            return new FlexData();
                    }
                }
                public string Type { get; set; }
                public string Message { get; set; }
                public FlexData FlexData { get; set; }
                public bool Seen { get; set; }
                public DateTime DateTime { get; set; }


                public void Action(string ActionName, FlexData data, Action<FlexData> OnResult = null)
                {
                    if (data == null)
                        data = new FlexData();

                    //JObject messagePacket = new JObject();
                    //messagePacket["MessageId"] = Id;
                    //messagePacket["ActionName"] = ActionName;

                    //messagePacket["FlexData"] = data.ToJObject();
                    //SendRawClanPacket("ActionMessage", messagePacket);

                    JObject Input = new JObject();
                    Input["Id"] = Id;
                    Input["ActionName"] = ActionName;
                    Input["FlexData"] = data.ToJObject();

                    Request("Clan.ActionMessage", Input, new Action<ResponseClass>((x) =>
                    {
                        FlexData resultFlexData = null;

                        if (x.result["Data"]["Result"] != null)
                            resultFlexData = FlexData.Parse((JObject)x.result["Data"]["Result"]);

                        if (OnResult != null)
                            OnResult(resultFlexData);

                    }), null);
                }

                public static MessageInClan Parse(JObject jObject, MemeberInClan Account = null)
                {
                    MessageInClan messageInClan = new MessageInClan();

                    if (Enum.TryParse((string)jObject["SysMessageType"], out SysMessageType sysMessageType))
                    {
                        messageInClan.SysMessageType = sysMessageType;
                    }
                    else
                    {
                        messageInClan.SysMessageType = SysMessageType.Chat;
                    }

                    messageInClan.Id = (string)jObject["Id"];
                    messageInClan.Nickname = (string)jObject["Nickname"];
                    messageInClan.FromAccountId = (string)jObject["FromUser"];
                    messageInClan.Type = (string)jObject["Type"];
                    messageInClan.Message = (string)jObject["Message"];
                    messageInClan.FlexData = FlexData.Parse(JObject.Parse((string)jObject["FlexData"]));
                    messageInClan.Seen = (bool)jObject["Seen"];
                    messageInClan.DateTime = (DateTime)jObject["DateTime"];

                    switch (messageInClan.SysMessageType)
                    {
                        case SysMessageType.MatchRequest:
                            messageInClan.MatchRequest = MatchRequestInClan.Parse((JObject.Parse((string)jObject["MetaData"])));
                            break;
                    }
                    return messageInClan;
                }
                public void Report(string Reason, Action OnSubmit = null, UnityEngine.Object Caller = null)
                {
                    JObject Input = new JObject();
                    Input["Id"] = Id;
                    Input["Reason"] = Reason;
                    Request("Report.Clan.Message", Input, new Action<ResponseClass>((x) =>
                    {
                        if (OnSubmit != null)
                            OnSubmit();

                    }), Caller);
                }

                public void Remove(Action OnSubmit = null, UnityEngine.Object Caller = null)
                {
                    JObject Input = new JObject();
                    Input["Id"] = Id;
                    Request("Clan.RemoveMessage", Input, new Action<ResponseClass>((x) =>
                    {
                        if (OnSubmit != null)
                            OnSubmit();

                    }), Caller);
                }
                public MatchRequestInClan MatchRequest { get; set; }

                public event D_Message OnRemove;
                public event D_Message OnUpdate;

                public void _OnUpdate()
                {
                    if (OnUpdate != null)
                        OnUpdate(this);
                }

                public void _OnRemove()
                {
                    if (OnRemove != null)
                        OnRemove(this);
                }
            }
            public class MatchRequestInClan
            {
                public MatchConfig MatchConfig { get; set; }
                public List<Member> Members { get; set; }

                public string SessionId { get; set; }
                public Status status { get; set; }
                public FinishResult Result { get; set; }
                public enum Status
                {
                    InMatching, InGame, Result, TimeOut, None
                }

                public class Member
                {
                    public string AccountId { get; set; }

                    private MemeberInClan alterNative;
                    public MemeberInClan Memeber
                    {
                        get
                        {
                            MemeberInClan member = Clan.Members.Find(i => i.AccountId == AccountId);

                            if (member == null)
                            {
                                if (alterNative == null)
                                {
                                    alterNative = new MemeberInClan();
                                    alterNative.AccountId = AccountId;
                                    alterNative.Access = AccessMode.Exit;
                                    alterNative.Nickname = "NONE";

                                }

                                return alterNative;
                            }

                            return member;
                        }
                    }
                    public FlexData MatchInputFlexData { get; set; }
                }
                public static MatchRequestInClan Parse(JObject jObject)
                {
                    MatchRequestInClan matchRequestInClan = new MatchRequestInClan();

                    matchRequestInClan.MatchConfig = MatchConfig.Parse((JObject)jObject["MatchConfig"]);

                    matchRequestInClan.Members = new List<Member>();

                    if (Enum.TryParse((string)jObject["Status"], out Status status))
                        matchRequestInClan.status = status;
                    else
                        matchRequestInClan.status = Status.None;

                    matchRequestInClan.SessionId = (string)jObject["SessionId"];

                    foreach (JObject jo in (JArray)jObject["Members"])
                    {
                        string AccountId = (string)jo["AccountId"];
                        Member member = new Member();
                        member.AccountId = AccountId;
                        member.MatchInputFlexData = FlexData.Parse((JObject)jo["MatchInputFlexData"]);

                        matchRequestInClan.Members.Add(member);
                    }
                    if (jObject["Result"].Type != JTokenType.Null)
                        matchRequestInClan.Result = FinishResult.Parse(JObject.Parse((string)jObject["Result"]));

                    return matchRequestInClan;


                }
            }

            public enum SysMessageType
            {
                Chat, MatchRequest, SharedMessage, Event,
            }
            #region Request Match
            public class RequestMatchResult
            {
                public bool Success { get; set; }
                public string Error { get; set; }
                public static RequestMatchResult Parse(JObject jObject)
                {
                    RequestMatchResult requestMatchResult = new RequestMatchResult();
                    requestMatchResult.Success = (bool)jObject["Success"];
                    requestMatchResult.Error = (string)jObject["Error"];
                    return requestMatchResult;
                }
            }
            public static void MatchMakeRequest(string MatchName, FlexData MatchInputFlexData, Action<MatchResult> OnResult, UnityEngine.Object Caller = null)
            {
                MatchMakeRequest(MatchName, MatchInputFlexData, "", "", new FlexData(), OnResult, Caller);
            }
            public static void MatchMakeRequest(string MatchName, FlexData MatchInputFlexData, string Type, string Message, FlexData MessageFlexData, Action<MatchResult> OnResult,
            UnityEngine.Object Caller = null)
            {
                if (MatchInputFlexData == null)
                    MatchInputFlexData = new FlexData();
                if (MessageFlexData == null)
                    MessageFlexData = new FlexData();

                JObject input = new JObject();
                input["MatchName"] = MatchName;
                input["MatchInputFlexData"] = MatchInputFlexData.ToJObject();
                input["MessageFlexData"] = MessageFlexData.ToJObject();
                input["Type"] = Type;
                Request("Clan.CreateMatchRequest", input, (result) =>
                {
                    if (OnResult != null)
                    {
                        MatchResult matchResult = MatchResult.Parse(result.result);
                        OnResult(matchResult);
                    }
                }
                , Caller);
            }

            public static void AcceptRequestMatch(string MessageId, FlexData MatchInputFlexData, Action<MatchResult> OnResult, UnityEngine.Object Caller = null)
            {

                if (MatchInputFlexData == null)
                    MatchInputFlexData = new FlexData();

                JObject input = new JObject();
                input["MessageId"] = MessageId;
                input["MatchInputFlexData"] = MatchInputFlexData.ToJObject();
                Request("Clan.AcceptMatchRequest", input, (result) =>
                {
                    if (OnResult != null)
                    {
                        MatchResult matchResult = MatchResult.Parse(result.result);
                        OnResult(matchResult);
                    }
                }
                , Caller);
            }
            public static void CancelRequestMatch(Action<CancelledMatchResult> OnResult, UnityEngine.Object Caller = null)
            {
                JObject jObject = new JObject();
                Request("Clan.CancelMatchRequest", jObject, (result) =>
                {
                    if (OnResult != null)
                    {
                        CancelledMatchResult requestMatchResult = CancelledMatchResult.Parse((JObject)result.result["Data"]);
                        OnResult(requestMatchResult);
                    }
                }
                , Caller);
            }
            #endregion


            public static void SendClanMessage(string Message)
            {
                SendClanMessage("", Message, new FlexData());
            }
            public static void SendClanMessage(string Type, string Message)
            {
                SendClanMessage(Type, Message, new FlexData());
            }
            public static void SendClanMessage(string Type, string Message, FlexData FlexData)
            {
                if (FlexData == null)
                    FlexData = new FlexData();

                JObject messagePacket = new JObject();

                messagePacket["Type"] = Type;
                messagePacket["Message"] = Message;
                messagePacket["FlexData"] = FlexData.ToJObject();

                SendRawClanPacket("NewMessage", messagePacket);
            }
            public static void SendIsTyping()
            {
                SendRawClanPacket("IsTyping");
            }
            private static void SendRawClanPacket(string Type)
            {
                SendRawClanPacket(Type, new JObject());
            }
            private static void SendRawClanPacket(string Type, JObject Data)
            {
                JObject packet = new JObject();

                packet["type"] = "Clan";

                packet["Data"] = new JObject();
                packet["Data"]["Type"] = Type;
                packet["Data"]["Data"] = Data;

                Send(packet.ToString(), true);
            }
            public enum AccessMode
            {
                Owner = 0,
                Admin = 1,
                User = 2,
                Pending = 3,
                Exit = 4
            }

            public static void SetInfo(JObject data)
            {
                Name = (string)data["Name"];
                ClanId = (string)data["ClanId"];
                UniqueId = (string)data["UniqueId"];
                ClanType = (ClanType)(int)data["ClanType"];
                AvatarFlexData = FlexData.Parse(JObject.Parse((string)data["AvatarFlexData"]));
                ProfileFlexData = FlexData.Parse(JObject.Parse((string)data["ProfileFlexData"]));

                TotalResourceValue = (double)data["TotalResourceValue"];
                MinClanResourceValue = (double)data["MinClanResourceValue"];

                BanTime = (DateTime)data["BanTime"];
                CreateDateTime = (DateTime)data["CreateDateTime"];
            }

            #region Client flexdata
            private static FlexData clientFlexDataChanges = new FlexData();
            private static bool clientFlexDataSyncing;
            private static void ClientFlexData_OnChange(string arg1, object arg2, FlexData arg3)
            {
                if (!clientFlexDataSyncing)
                    Instance.StartCoroutine(SyncingClientFlexData());
            }
            private static IEnumerator SyncingClientFlexData()
            {
                clientFlexDataSyncing = true;
                yield return new WaitForEndOfFrame();
                clientFlexDataSyncing = false;

                if (clientFlexDataChanges.GetProperties().Count > 0)
                {
                    JObject packet = new JObject();
                    packet["DomainName"] = "Client";
                    packet["Diff"] = clientFlexDataChanges.ToJObject();
                    SendRawClanPacket("FlexData.Update", packet);
                    clientFlexDataChanges.Clear();
                }
            }
            #endregion
            public static void InitData(bool exist, JObject data)
            {
                Messages = new List<MessageInClan>();
                Members = new List<MemeberInClan>();
                CachedMessages = new List<MessageInClan>();
                ClientFlexData = new FlexData();
                clientFlexDataChanges = new FlexData();
                Exist = exist;
                clientFlexDataSyncing = false;
                if (Exist)
                {

                    SetInfo(data);

                    foreach (JObject p in (JArray)data["Users"])
                    {
                        Members.Add(MemeberInClan.Parse(p));
                    }

                    foreach (JObject p in (JArray)data["Messages"])
                    {
                        string AccountId = (string)p["FromUser"];
                        Messages.Add(MessageInClan.Parse(p, Members.Where(i => i.AccountId == AccountId).FirstOrDefault()));
                    }

                    if (data["ClientFlexData"] != null)
                        ClientFlexData = FlexData.Pars((JObject)data["ClientFlexData"], clientFlexDataChanges);

                    ClientFlexData.OnChange += ClientFlexData_OnChange;

                    if (OnSetClan != null)
                        OnSetClan();
                }
                else
                {
                    if (OnUnsetClan != null)
                        OnUnsetClan();
                }
            }



            public static void GetMessage(string messageId, Action<MessageInClan> OnResult = null)
            {
                MessageInClan result = null;
                result = Messages.Find(i => i != null && i.Id == messageId);

                if (result == null)
                    result = CachedMessages.Find(i => i != null && i.Id == messageId);

                if (result == null)
                {
                    JObject Input = new JObject();
                    Input["messageId"] = messageId;

                    Request("Clan.GetMessage", Input, new Action<ResponseClass>((x) =>
                    {
                        result = CachedMessages.Find(i => i != null && i.Id == messageId);

                        if (result == null)
                        {
                            if (x.result["Data"].Type != JTokenType.Null)
                                result = MessageInClan.Parse((JObject)x.result["Data"]);

                            if (result != null && !CachedMessages.Exists(i => i != null && i.Id == messageId))
                                CachedMessages.Add(result);
                        }

                        if (OnResult != null)
                            OnResult(result);

                    }), null);
                }
                else
                {
                    if (OnResult != null)
                        OnResult(result);
                }


            }
            public static void OnRecivedRawPacket(string Type, JObject data)
            {

                switch (Type)
                {
                    case "NewMessage":
                        {
                            MessageInClan messageInClan = MessageInClan.Parse(data);

                            Messages.Add(messageInClan);

                            if (OnAddMessage != null)
                                OnAddMessage(messageInClan);
                        }
                        break;
                    case "UpdateMessage":
                        {
                            MessageInClan messageInClan = MessageInClan.Parse(data);

                            MessageInClan findMessage = Messages.Find(i => i.Id == messageInClan.Id);

                            if (findMessage == null)
                                findMessage = CachedMessages.Find(i => i.Id == messageInClan.Id);

                            if (findMessage != null)
                            {
                                findMessage.FromAccountId = messageInClan.FromAccountId;
                                findMessage.Nickname = messageInClan.Nickname;
                                findMessage.Type = messageInClan.Type;
                                findMessage.SysMessageType = messageInClan.SysMessageType;
                                findMessage.Message = messageInClan.Message;
                                findMessage.FlexData = messageInClan.FlexData;
                                findMessage.DateTime = messageInClan.DateTime;
                                findMessage.Seen = messageInClan.Seen;
                                findMessage.MatchRequest = messageInClan.MatchRequest;

                                findMessage._OnUpdate();
                                OnEditMessage?.Invoke(findMessage);
                            }
                        }
                        break;
                    case "RemoveMessage":
                        {
                            string MessageId = (string)data["MessageId"];

                            MessageInClan findMessage = Messages.Find(i => i.Id == MessageId);

                            if (findMessage == null)
                                findMessage = CachedMessages.Find(i => i.Id == MessageId);


                            if (findMessage != null)
                            {
                                Messages.Remove(findMessage);
                                CachedMessages.Remove(findMessage);
                            }

                            if (findMessage != null)
                                findMessage._OnRemove();
                        }
                        break;
                    case "IsTyping":
                        {
                            string FromUser = (string)data["FromUser"];
                            string Nickname = (string)data["Nickname"];
                            if (OnIsTyping != null)
                                OnIsTyping(FromUser, Nickname);
                        }
                        break;
                    case "User.Add":
                        {
                            MemeberInClan userInClan = MemeberInClan.Parse(data);
                            Members.Add(userInClan);
                            if (OnAddUser != null)
                                OnAddUser(userInClan);
                        }
                        break;
                    case "User.Left":
                        {
                            MemeberInClan userInClan = MemeberInClan.Parse(data);
                            MemeberInClan u = Members.Find(i => i.AccountId == userInClan.AccountId);

                            Members.Remove(u);

                            if (OnRemovedUser != null)
                                OnRemovedUser(u);
                        }
                        break;
                    case "User.Update":
                        {
                            MemeberInClan userInClan = MemeberInClan.Parse(data);

                            MemeberInClan u = Members.Find(i => i.AccountId == userInClan.AccountId);
                            if (u != null)
                            {
                                u.Access = userInClan.Access;
                                u.Nickname = userInClan.Nickname;
                                u.Resource = userInClan.Resource;

                                if (OnUpdateUser != null)
                                    OnUpdateUser(u);
                            }
                        }
                        break;
                    case "SetBanTime":
                        {
                            BanTime = (DateTime)data["DateTime"];
                            if (OnChangeBanTime != null)
                                OnChangeBanTime();
                        }
                        break;
                    case "Clan.UpdateInfo":
                        {
                            SetInfo(data);
                            if (OnChangeClanInfo != null)
                                OnChangeClanInfo();
                        }
                        break;
                    case "Clan.UpdateTotalResource":
                        {
                            TotalResourceValue = (double)data["Value"];
                            if (OnChangeClanInfo != null)
                                OnChangeClanInfo();
                        }
                        break;
                    case "FlexData.Update":
                        {
                            string domainName = (string)data["DomainName"];
                            JObject diff = (JObject)data["Diff"];
                            if (domainName == "Client")
                            {
                                ClientFlexData.Combine(diff, false, false);
                            }
                        }
                        break;
                }
            }

            public static void CreateClan(
                string ClanName,
                ClanType ClanType,
                FlexData AvatarFlexData,
                FlexData ProfileFlexData,
                double MinClanResourceValue,
                Action<CreateClassResult> OnResult,
                UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();

                if (AvatarFlexData == null)
                    AvatarFlexData = new FlexData();

                if (ProfileFlexData == null)
                    ProfileFlexData = new FlexData();

                Input["Name"] = ClanName;
                Input["ClanType"] = (int)ClanType;
                Input["AvatarFlexData"] = AvatarFlexData.ToJObject();
                Input["ProfileFlexData"] = ProfileFlexData.ToJObject();
                Input["MinClanResourceValue"] = MinClanResourceValue;

                Request("Clan.CreateClan", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                    {
                        CreateClassResult result = CreateClassResult.Parse((JObject)x.result["Data"]);
                        OnResult(result);
                    }
                }), CallerObject);
            }

            public class CreateClassResult
            {
                public string ClanId { get; set; }
                public Status status { get; set; }
                public enum Status
                {
                    CreatedSuccessful = 0,
                    AlreadyInClan = 1,
                    Error = 2,
                }
                public static CreateClassResult Parse(JObject jObject)
                {
                    CreateClassResult createClassResult = new CreateClassResult();

                    createClassResult.status = (Status)(int)jObject["Status"];
                    if (createClassResult.status == Status.CreatedSuccessful)
                    {
                        createClassResult.ClanId = (string)jObject["ClanId"];
                    }

                    return createClassResult;
                }
            }

            public static void Search(
                string SearchText = "",
                ClanSearchType clanSearchType = ClanSearchType.All,
                double minResource = -1,
                double maxResource = -1,
                string Country = "",
                string City = "",
                int Page = 1,
                int PerPage = 30,
                Action<SearchResult> OnResult = null,
                UnityEngine.Object CallerObject = null)
            {
                //. SearchResult.Parse()

                JObject Input = new JObject();
                Input["SearchText"] = SearchText;
                Input["ClanSearchType"] = (int)clanSearchType;
                Input["MinResource"] = minResource;
                Input["MaxResource"] = maxResource;
                Input["Country"] = Country;
                Input["City"] = City;

                Input["Page"] = Page;
                Input["PerPage"] = PerPage;

                Request("Clan.Search", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(SearchResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);




            }
            public class SearchResult
            {
                public Status status { get; set; }

                public List<Row> Items { get; set; }

                public class Row
                {
                    public string ClanId { get; set; }
                    public string ClanName { get; set; }
                    public string UniqueId { get; set; }
                    public FlexData AvatarFlexData { get; set; }
                    public FlexData ProfileFlexData { get; set; }
                    public int Members { get; set; }
                    public int ClanCapacity { get; set; }
                    public double MinClanResourceValue { get; set; }
                    public double TotalResourceValue { get; set; }

                    public ClanType ClanType { get; set; }

                    public static Row Parse(JObject jObject)
                    {
                        Row row = new Row();

                        row.ClanId = (string)jObject["ClanId"];

                        row.ClanName = (string)jObject["ClanName"];
                        row.UniqueId = (string)jObject["UniqueId"];

                        row.AvatarFlexData = FlexData.Parse(JObject.Parse((string)jObject["AvatarFlexData"]));
                        row.ProfileFlexData = FlexData.Parse(JObject.Parse((string)jObject["ProfileFlexData"]));

                        row.Members = (int)jObject["Members"];
                        row.ClanCapacity = (int)jObject["UserCapacity"];
                        row.MinClanResourceValue = (int)jObject["MinClanResourceValue"];
                        row.TotalResourceValue = (int)jObject["TotalResourceValue"];
                        row.ClanType = (ClanType)(int)jObject["ClanType"];

                        return row;
                    }
                }

                public static SearchResult Parse(JObject jObject)
                {
                    SearchResult searchResult = new SearchResult();

                    searchResult.status = (Status)(int)jObject["Status"];

                    searchResult.Items = new List<Row>();

                    foreach (JObject i in (JArray)jObject["Items"])
                        searchResult.Items.Add(Row.Parse(i));


                    return searchResult;
                }

                public enum Status
                {
                    Successful = 0,
                    Error = 1
                }
            }

            public static void ClanDetails(string ClanId,
                Action<DetailsResult> OnResult = null,
                UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["ClanId"] = ClanId;

                Request("Clan.ClanDetails", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(DetailsResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }


            public class DetailsResult
            {
                public Status status { get; set; }
                public string ClanId { get; set; }
                public string ClanName { get; set; }
                public string UniqueId { get; set; }
                public FlexData AvatarFlexData { get; set; }
                public FlexData ProfileFlexData { get; set; }
                public int Members { get; set; }
                public int ClanCapacity { get; set; }
                public double MinClanResourceValue { get; set; }
                public double TotalResourceValue { get; set; }

                public ClanType ClanType { get; set; }

                public List<User> Users { get; set; }
                public List<BlockUser> BlockUsers { get; set; }
                public class BlockUser
                {
                    public string AccountId { get; set; }
                    public string Nickname { get; set; }
                    public string UniqueId { get; set; }
                    public bool IsOnline { get; set; }
                    public bool InGame { get; set; }
                    public FlexData Avatar { get; set; }
                    private JObject Resources { get; set; }

                    public float GetResource(string Name, float Alter = 0)
                    {
                        if (Resources == null)
                            return Alter;

                        if (Resources.Property(Name) != null)
                        {
                            return (float)Resources[Name];
                        }
                        else
                        {
                            return Alter;
                        }
                    }
                    public static BlockUser Parse(JObject jObject)
                    {
                        BlockUser user = new BlockUser();

                        user.AccountId = (string)jObject["AccountId"];
                        user.UniqueId = (string)jObject["UniqueId"];
                        user.IsOnline = (bool)jObject["IsOnline"];
                        user.InGame = (bool)jObject["InGame"];
                        user.Nickname = (string)jObject["Nickname"];
                        user.Resources = (JObject)jObject["Resources"];
                        string avatar = (string)jObject["Avatar"];

                        if (avatar != null)
                            user.Avatar = FlexData.Parse(JObject.Parse(avatar));
                        else
                            user.Avatar = new FlexData();

                        return user;
                    }
                }
                public class User
                {
                    public string AccountId { get; set; }
                    public string Nickname { get; set; }
                    public string UniqueId { get; set; }
                    public FlexData Avatar { get; set; }
                    public bool IsOnline { get; set; }
                    public bool InGame { get; set; }
                    public ClanInfo ClanInfo { get; set; }
                    private JObject Resources { get; set; }
                    public AccessMode Access { get; set; }

                    public float GetResource(string Name, float Alter = 0)
                    {
                        if (Resources == null)
                            return Alter;

                        if (Resources.Property(Name) != null)
                        {
                            return (float)Resources[Name];
                        }
                        else
                        {
                            return Alter;
                        }
                    }

                    public static User Parse(JObject jObject)
                    {
                        User user = new User();

                        user.AccountId = (string)jObject["AccountId"];
                        user.UniqueId = (string)jObject["UniqueId"];
                        user.IsOnline = (bool)jObject["IsOnline"];
                        user.InGame = (bool)jObject["InGame"];
                        user.Nickname = (string)jObject["Nickname"];
                        user.Resources = (JObject)jObject["Resources"];
                        user.Access = (AccessMode)(int)jObject["Access"];

                        string avatar = (string)jObject["Avatar"];

                        if (avatar != null)
                            user.Avatar = FlexData.Parse(JObject.Parse(avatar));
                        else
                            user.Avatar = new FlexData();

                        if (jObject["ClanInfo"] != null)
                            user.ClanInfo = ClanInfo.Parse((JObject)jObject["ClanInfo"]);
                        else
                            user.ClanInfo = null;

                        return user;
                    }
                }

                public static DetailsResult Parse(JObject jObject)
                {
                    DetailsResult detailsResult = new DetailsResult();

                    detailsResult.status = (Status)(int)jObject["Status"];

                    if (detailsResult.status == Status.Successful)
                    {
                        detailsResult.ClanId = (string)jObject["ClanId"];
                        detailsResult.ClanName = (string)jObject["ClanName"];
                        detailsResult.UniqueId = (string)jObject["UniqueId"];

                        detailsResult.AvatarFlexData = FlexData.Parse(JObject.Parse((string)jObject["AvatarFlexData"]));
                        detailsResult.ProfileFlexData = FlexData.Parse(JObject.Parse((string)jObject["ProfileFlexData"]));

                        detailsResult.Members = (int)jObject["Members"];
                        detailsResult.ClanCapacity = (int)jObject["UserCapacity"];
                        detailsResult.MinClanResourceValue = (double)jObject["MinClanResourceValue"];
                        detailsResult.TotalResourceValue = (double)jObject["TotalResourceValue"];

                        detailsResult.ClanType = (ClanType)(int)jObject["ClanType"];

                        detailsResult.Users = new List<User>();

                        foreach (JObject jo in (JArray)jObject["Users"])
                        {
                            detailsResult.Users.Add(User.Parse(jo));
                        }
                        detailsResult.BlockUsers = new List<BlockUser>();
                        foreach (JObject jo in (JArray)jObject["BlockUsers"])
                        {
                            detailsResult.BlockUsers.Add(BlockUser.Parse(jo));
                        }

                    }
                    return detailsResult;
                }
                public void Report(string Reason, Action OnSubmit = null, UnityEngine.Object Caller = null)
                {
                    JObject Input = new JObject();
                    Input["ClanId"] = ClanId;
                    Input["Reason"] = Reason;
                    Request("Report.Clan", Input, new Action<ResponseClass>((x) =>
                    {
                        if (OnSubmit != null)
                            OnSubmit();
                    }), Caller);
                }
                public enum Status
                {
                    Successful = 0,
                    NotFoundClan = 1,
                    Error = 2,
                }

            }

            public static void JoinToClan(string ClanId,
            Action<JoinResult> OnResult = null,
            UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["ClanId"] = ClanId;

                Request("Clan.Join", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(JoinResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }
            public class JoinResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NotAllow = 1,
                    Error = 2,
                    AlreadyInClan = 3,
                    ClanIsFull = 4,
                    ClanIsClosed = 5,
                    NotFoundClan = 6,
                }


                public static JoinResult Parse(JObject jObject)
                {
                    JoinResult joinResult = new JoinResult();
                    joinResult.status = (Status)(int)jObject["Status"];
                    return joinResult;
                }
            }


            public static void LeaveClan(
            Action<LeftResult> OnResult = null,
            UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Request("Clan.Leave", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(LeftResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }

            public class LeftResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NoClan = 1,
                    Error = 2,
                }

                public static LeftResult Parse(JObject jObject)
                {
                    LeftResult leftResult = new LeftResult();
                    leftResult.status = (Status)(int)jObject["Status"];
                    return leftResult;
                }
            }



            public static void RemoveMemeber(string AccountId, Action<RemoveResult> OnResult = null, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["TargetAccountId"] = AccountId;
                Request("Clan.RemoveMember", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(RemoveResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }

            public class RemoveResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NoPermission = 1,
                    Error = 2,
                }
                public static RemoveResult Parse(JObject jObject)
                {
                    RemoveResult result = new RemoveResult();
                    result.status = (Status)(int)jObject["Status"];
                    return result;
                }
            }
            public static void ChangeSetting(
                string Name,
                FlexData avatarFlexData,
                FlexData profileFlexData,
                ClanType clanType,
                int MinClanResourceValue,
                Action<ChangeSettingResult> OnResult = null, UnityEngine.Object CallerObject = null)
            {

                JObject Input = new JObject();
                Input["Name"] = Name;
                Input["AvatarFlexData"] = avatarFlexData.ToJObject();
                Input["ProfileFlexData"] = profileFlexData.ToJObject();
                Input["ClanType"] = (int)clanType;
                Input["MinClanResourceValue"] = MinClanResourceValue;
                Request("Clan.ChangeSetting", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(ChangeSettingResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }
            public class ChangeSettingResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NotFoundClan = 1,
                    Error = 2,
                    NoPermission = 3,
                }
                public static ChangeSettingResult Parse(JObject jObject)
                {
                    ChangeSettingResult setSettingResult = new ChangeSettingResult();

                    setSettingResult.status = (Status)(int)jObject["Status"];
                    return setSettingResult;
                }
            }

            public static void ChangeMemberAccess(string AccountId, AccessMode accessMode,
            Action<ChangeAccessResult> OnResult = null,
            UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["TargetAccountId"] = AccountId;
                Input["Access"] = (int)accessMode;
                Request("Clan.ChangeMemberAccess", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(ChangeAccessResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }
            public class ChangeAccessResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NoPermission = 1,
                    NotFoundUser = 2,
                    NotFoundClan = 3,
                    Error = 4,
                }
                public static ChangeAccessResult Parse(JObject jObject)
                {
                    ChangeAccessResult result = new ChangeAccessResult();
                    result.status = (Status)(int)jObject["Status"];
                    return result;
                }
            }



            public static void AddToBlocklist(string AccountId, Action<AddOrRemoveBlockListResult> OnResult = null, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["TargetAccountId"] = AccountId;
                Request("Clan.AddToBlocklist", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(AddOrRemoveBlockListResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }
            public static void RemoveFromBlocklist(string AccountId, Action<AddOrRemoveBlockListResult> OnResult = null, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["TargetAccountId"] = AccountId;
                Request("Clan.RemoveFromBlocklist", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                        OnResult(AddOrRemoveBlockListResult.Parse((JObject)x.result["Data"]));

                }), CallerObject);
            }
            public class AddOrRemoveBlockListResult
            {
                public Status status { get; set; }
                public enum Status
                {
                    Successful = 0,
                    NoPermission = 1,
                    Error = 2,
                }
                public static AddOrRemoveBlockListResult Parse(JObject jObject)
                {
                    AddOrRemoveBlockListResult result = new AddOrRemoveBlockListResult();
                    result.status = (Status)(int)jObject["Status"];
                    return result;
                }
            }

        }
        public enum ClanSearchType
        {
            Public = 0,
            Private = 1,
            Closed = 2,
            All = 3,
        }
        public enum ClanType
        {
            Public = 0,
            Private = 1,
            Closed = 2,
        }

    }
}
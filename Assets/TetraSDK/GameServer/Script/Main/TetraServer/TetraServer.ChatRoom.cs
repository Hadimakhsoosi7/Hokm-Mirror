using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;

namespace Tetra
{
    public partial class TetraServer
    {
        public class ChatRoom
        {
            public string Id { get; private set; }
            public delegate void D_MessageInClan(ChatRoom chatRoom, Message message);
            public delegate void D_EventClan(ChatRoom chatRoom);

            public delegate void D_IsTyping(ChatRoom chatRoom, string AccountId, string Nickname);

            public event D_MessageInClan OnNewMessage;
            public event D_IsTyping OnIsTyping;
            public event D_EventClan OnChangeOnlines;


            public int Onlines { get; private set; }
            public TimeSpan TimeSpan { get; private set; }

            public static void Join(string roomId, Action<FuncResult<ChatRoom>> OnResult, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["RoomId"] = roomId;

                Request("ChatRoom.Join", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)

                    {
                        if ((int)x.result["Status"] == 0)
                        {
                            ChatRoom chatRoom = Parse((JObject)x.result["Item"]);
                            TetraServerHelper.chatRooms.RemoveAll(i => i.Id == chatRoom.Id);
                            TetraServerHelper.chatRooms.Add(chatRoom);
                            OnResult?.Invoke(FuncResult<ChatRoom>.Successful(chatRoom));
                        }
                        else
                        {
                            OnResult?.Invoke(FuncResult<ChatRoom>.Error((string)x.result["Error"]));
                        }
                    }

                }), Caller);
            }
            public void Leave(Action<FuncResult<bool>> OnResult, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["RoomId"] = Id;

                Request("ChatRoom.Leave", Input, new Action<ResponseClass>((x) =>
                {
                    if ((int)x.result["Status"] == 0)
                    {
                        TetraServerHelper.chatRooms.RemoveAll(i => i.Id == Id);
                        if (OnResult != null)
                            OnResult?.Invoke(FuncResult<bool>.Successful(true));
                    }
                    else
                    {
                        if (OnResult != null)
                            OnResult?.Invoke(FuncResult<bool>.Error((string)x.result["Error"]));
                    }

                }), Caller);
            }
            public void SendMessage(string body, Action<FuncResult<bool>> OnResult, UnityEngine.Object Caller = null)
            {
                SendMessage("", body, OnResult, Caller);
            }
            public void SendMessage(string type, string body, Action<FuncResult<bool>> OnResult, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["RoomId"] = Id;
                Input["Type"] = type;
                Input["Body"] = body;

                Request("ChatRoom.SendMessage", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                    {
                        if ((int)x.result["Status"] == 0)
                            OnResult?.Invoke(FuncResult<bool>.Successful(true));
                        else
                        {
                            OnResult?.Invoke(FuncResult<bool>.Error((string)x.result["Error"]));
                        }
                    }

                }), Caller);
            }
            public void SendIsTyping(Action<FuncResult<bool>> OnResult, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["RoomId"] = Id;
                Request("ChatRoom.SendIsTyping", Input, new Action<ResponseClass>((x) =>
                {
                    if (OnResult != null)
                    {
                        if ((int)x.result["Status"] == 0)
                            OnResult?.Invoke(FuncResult<bool>.Successful(true));
                        else
                        {
                            OnResult?.Invoke(FuncResult<bool>.Error((string)x.result["Error"]));
                        }
                    }

                }), Caller);
            }
            private void SendInternalData(string Type, JObject Data)
            {
                JObject jsonObject = new JObject();
                jsonObject["type"] = "chatRoom.internal";
                jsonObject["roomId"] = Id;
                jsonObject["dataType"] = Type;
                jsonObject["data"] = Data;

                Send(jsonObject.ToString(), true);
            }

            public List<Message> messages = new List<Message>();

            public void _InternalPacket(string type, JObject data)
            {

                switch (type)
                {
                    case "sendMessage":
                        {
                            Message message = Message.Parse((JObject)data["message"]);

                            messages.Add(message);

                            if (messages.Count > 100)
                                messages.RemoveAt(0);
                            OnNewMessage?.Invoke(this, message);
                        }
                        break;
                    case "isTyping":
                        {
                            User user = User.Parse(data);
                            OnIsTyping?.Invoke(this, user.AccountId, user.Nickname);
                        }
                        break;
                    case "changeOnlineUsers":
                        {
                            Onlines = (int)data["value"];
                            //data
                            OnChangeOnlines?.Invoke(this);
                        }
                        break;
                }
            }
            public class User
            {
                public string AccountId { get; set; }
                public string Avatar { get; set; }

                public bool IsOwner { get { return TetraServer.AccountId == AccountId; } }
                public string Nickname { get; set; }
                public JObject Resource { get; set; }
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


                public static User Parse(JObject jObject)
                {
                    User user = new User();
                    user.AccountId = (string)jObject["accountId"];
                    user.Nickname = (string)jObject["nickname"];
                    user.Avatar = (string)jObject["avatar"];

                    user.Resource = (JObject)jObject["resources"];
                    return user;
                }
            }
            public class Message
            {
                public ChatRoom Room { get; set; }
                public string Id { get; set; }
                public User User { get; private set; }
                public string Type { get; set; }
                public string Body { get; set; }
                public TimeSpan TimeSpan { get; set; }

                public void Report(string Reason, Action OnSubmit = null, UnityEngine.Object Caller = null)
                {
                    JObject Input = new JObject();
                    Input["RoomId"] = Room.Id;
                    Input["Id"] = Id;
                    Input["Reason"] = Reason;
                    Request("Report.ChatRoom.Message", Input, new Action<ResponseClass>((x) =>
                    {
                        if (OnSubmit != null)
                            OnSubmit();

                    }), Caller);
                }
                public static Message Parse(JObject jObject)
                {
                    Message message = new Message();
                    message.Id = (string)jObject["id"];
                    message.Type = (string)jObject["type"];
                    message.Body = (string)jObject["body"];
                    message.TimeSpan = (TimeSpan)jObject["timeSpan"];

                    message.User = new User();
                    if (((JObject)jObject["user"]) != null)
                    {
                        message.User.AccountId = (string)jObject["user"]["id"];
                        message.User.Nickname = (string)jObject["user"]["nickname"];
                        message.User.Resource = (JObject)jObject["user"]["resources"];
                        message.User.Avatar = (string)jObject["user"]["avatar"];
                    }
                    else
                    {
                        message.User.AccountId = (string)jObject["accountId"];
                        message.User.Nickname = (string)jObject["nickname"];
                    }

                    return message;
                }
            }
            public static ChatRoom Parse(JObject jObject)
            {
                ChatRoom chatRoom = new ChatRoom();
                chatRoom.Id = (string)jObject["Id"];
                chatRoom.TimeSpan = (TimeSpan)jObject["TimeSpan"];

                chatRoom.messages = new List<Message>();

                foreach (JObject mObject in (JArray)jObject["Messages"])
                {
                    chatRoom.messages.Add(Message.Parse(mObject));
                }
                return chatRoom;
            }
        }

    }
}
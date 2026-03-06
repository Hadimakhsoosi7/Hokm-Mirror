using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Data;
namespace Tetra
{
    public partial class TetraServer
    {
        public static class Inbox
        {
            public delegate void ON_MESSAGE(InboxMessage message);
            public static event ON_MESSAGE OnNewMessage;
            public static int UnreadMessages { get; set; }
            public static int InboxMessages { get; set; }
            public static void Get(int page, int perPage, Action<List<InboxMessage>> onResult)
            {
                JObject Input = new JObject();
                Input["page"] = page;
                Input["perPage"] = perPage;

                Request("Inbox.GetList", Input, (x) =>
                {
                    List<InboxMessage> res = new List<InboxMessage>();

                    foreach (JObject jo in (JArray)x.result["Items"])
                        res.Add(InboxMessage.Parse(jo));

                    if (onResult != null)
                    {
                        onResult(res);
                    }
                });
            }
            public static void Get(string messageId, Action<InboxMessage> onResult)
            {
                JObject Input = new JObject();
                Input["messageId"] = messageId;
                Request("Inbox.Get", Input, (x) =>
                {
                    JObject message = (JObject)x.result["Item"];
                    if (onResult != null)
                    {
                        if (message == null)
                            onResult(null);
                        else
                            onResult(InboxMessage.Parse(message));
                    }
                });
            }
            public static void Send(string accountId, string subject, string body, Action<bool> onResult)
            {
                Send(accountId, subject, body, new FlexData(), onResult);
            }

            public static void Send(string accountId, string subject, string body, FlexData flexData, Action<bool> onResult)
            {
                if (flexData == null)
                    flexData = new FlexData();

                JObject Input = new JObject();
                Input["accountId"] = accountId;
                Input["subject"] = subject;
                Input["body"] = body;
                Input["flexData"] = flexData.ToJObject();

                Request("Inbox.Send", Input, (x) =>
                {
                    if (onResult != null)
                        onResult(true);
                });
            }
            public static void Remove(string messageId, Action<bool> onResult)
            {
                JObject Input = new JObject();
                Input["Id"] = messageId;

                Request("Inbox.Remove", Input, (x) =>
                {
                    bool status = (bool)x.result["Status"];
                    if (status)
                        InboxMessages--;

                    if (onResult != null)
                        onResult(status);
                });
            }

            public static void ___RAW_PACKET___(string Type, JObject data)
            {
                switch (Type)
                {
                    case "NewMessage":
                        {
                            InboxMessages++;
                            UnreadMessages++;
                            if (OnNewMessage != null)
                            {
                                InboxMessage message = InboxMessage.Parse((JObject)data["message"]);
                                OnNewMessage?.Invoke(message);
                            }
                        }
                        break;

                }
            }

        }

    }
}
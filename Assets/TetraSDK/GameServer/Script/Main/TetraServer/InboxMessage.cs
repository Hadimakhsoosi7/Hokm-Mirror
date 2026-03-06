using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;
namespace Tetra
{
    public class InboxMessage
    {
        public string id { get; private set; }
        public string fromId { get; private set; }
        public string subject { get; private set; }
        public string body { get; private set; }
        public FlexData flexData { get; private set; }
        public DateTime dateTime { get; private set; }
        public bool isRead { get; private set; }
        public bool IsFromServer
        {
            get { return fromId == "SERVER" ? true : false; }
        }
        public TetraServer.AccountInfo fromAccount { get; private set; }

        public static InboxMessage Parse(JObject jObject)
        {
            InboxMessage inboxMessage = new InboxMessage();
            inboxMessage.id = (string)jObject["id"];
            inboxMessage.fromId = (string)jObject["fromId"];
            inboxMessage.subject = (string)jObject["subject"];
            inboxMessage.body = (string)jObject["body"];
            inboxMessage.flexData = FlexData.Parse(JObject.Parse((string)jObject["flexData"]));
            inboxMessage.dateTime = (DateTime)jObject["dateTime"];
            inboxMessage.isRead = (bool)jObject["isRead"];

            if (jObject["fromAccount"].Type != JTokenType.Null)
                inboxMessage.fromAccount = TetraServer.AccountInfo.Parse((JObject)jObject["fromAccount"]);

            return inboxMessage;
        }

        public void Action(string ActionName, FlexData data, Action<FlexData> OnResult = null)
        {
            if (data == null)
                data = new FlexData();

            JObject Input = new JObject();
            Input["Id"] = id;
            Input["ActionName"] = ActionName;
            Input["FlexData"] = data.ToJObject();

            TetraServer.Request("Inbox.ActionMessage", Input, new Action<ResponseClass>((x) =>
            {
                FlexData resultFlexData = null;

                if (x.result["Data"].Type != JTokenType.Null)
                {
                    resultFlexData = FlexData.Parse((JObject)x.result["Data"]["outputFlexData"]);

                    InboxMessage updatedMessage = Parse((JObject)x.result["Data"]["updatedMessage"]);

                    subject = updatedMessage.subject;
                    body = updatedMessage.body;
                    flexData = updatedMessage.flexData;
                    isRead = updatedMessage.isRead;
                    fromAccount = updatedMessage.fromAccount;

                    if (OnResult != null)
                        OnResult(resultFlexData);
                }
                else
                {

                }

            }), null);
        }
        public void Seen(Action<bool> onResult)
        {
            JObject Input = new JObject();
            Input["Id"] = id;

            TetraServer.Request("Inbox.ReadMessage", Input, (x) =>
            {
                bool status = (bool)x.result["Status"];

                if (status)
                    TetraServer.Inbox.UnreadMessages--;

                if (onResult != null)
                    onResult(status);
            });
        }
    }
}
using Newtonsoft.Json.Linq;
using System;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class Analytics
        {
            public static void AddEvent(string EventName, float Value = 1)
            {
                JObject packet = new JObject();
                packet["type"] = "Analytics.AddEvent";
                packet["Data"] = new JObject();
                packet["Data"]["EventName"] = EventName;
                packet["Data"]["Value"] = Value;

                Instance.gameConnection.Send(packet.ToString(), false, true);
            }
        }
    }
}
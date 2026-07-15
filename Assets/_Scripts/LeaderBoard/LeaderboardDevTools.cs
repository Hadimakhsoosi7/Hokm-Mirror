using UnityEngine;
using Tetra.Data;
using Newtonsoft.Json.Linq;

namespace Tetra
{
    public class LeaderboardDevTools : MonoBehaviour
    {
        // اختصاص این متد به دکمه "اول شدن در دیروز"
        public void Btn_MakeMeFirstYesterday()
        {
            SendLeaderboardTestRequest("MakeFirst", "Yesterday");
        }

        // اختصاص این متد به دکمه "حذف من از لیدربرد دیروز"
        public void Btn_RemoveMeYesterday()
        {
            SendLeaderboardTestRequest("Remove", "Yesterday");
        }

        // در صورت نیاز برای تست لیدربرد امروز:
        public void Btn_MakeMeFirstToday()
        {
            SendLeaderboardTestRequest("MakeFirst", "Today");
        }

        private void SendLeaderboardTestRequest(string action, string targetDay)
        {
            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");
            if (entity == null)
            {
                Debug.LogError("Leaderboard Entity Not Found!");
                return;
            }

            FlexData requestData = new FlexData();
            requestData["Action"].asString = action;
            requestData["TargetDay"].asString = targetDay;

            Debug.Log($"Sending Dev Request: {action} for {targetDay}...");

            entity.RPC("Dev_TestLeaderboard", (RPCCallBack cb) =>
            {
                if (cb.Success)
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["Status"]?.ToString() == "Success")
                    {
                        Debug.Log($"<color=green>SUCCESS:</color> {action} applied to {json["TargetLeaderboard"]}");
                    }
                    else
                    {
                        Debug.LogError("Server Logic Error: " + json["Message"]);
                    }
                }
                else
                {
                    Debug.LogError("RPC Failed: " + cb.Error);
                }
            }, requestData);
        }
    }
}
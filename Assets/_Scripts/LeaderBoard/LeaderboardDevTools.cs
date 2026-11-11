using UnityEngine;
using Tetra.Data;
using Newtonsoft.Json.Linq;

namespace Tetra
{
    public class LeaderboardDevTools : MonoBehaviour
    {
        // 🟢 متد جدید برای وصل کردن به دکمه انتقال در یونیتی
        public void Btn_MigrateLeaderboards()
        {
            SendLeaderboardTestRequest("Migrate", "Today");
        }

        public void Btn_MakeMeFirstYesterday()
        {
            SendLeaderboardTestRequest("MakeFirst", "Yesterday");
        }

        public void Btn_RemoveMeYesterday()
        {
            SendLeaderboardTestRequest("Remove", "Yesterday");
        }

        public void Btn_MakeMeFirstToday()
        {
            SendLeaderboardTestRequest("MakeFirst", "Today");
        }

        private void SendLeaderboardTestRequest(string action, string targetDay)
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            // Dev-only server request: never sent from a release build.
            // The Btn_* methods stay so the Menu scene button bindings still resolve.
            return;
#else
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Leaderboard, ServerEntities.Manager);
            if (entity == null)
            {
                Debug.LogError("Leaderboard Entity Not Found!");
                return;
            }

            FlexData requestData = new FlexData();
            requestData["Action"].asString = action;
            requestData["TargetDay"].asString = targetDay;

            GameLog.Log($"Sending Dev Request: {action} for {targetDay}...");

            entity.RPC("Dev_TestLeaderboard", (RPCCallBack cb) =>
            {
                if (cb.Success)
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["Status"]?.ToString() == "Success")
                    {
                        // بررسی اینکه آیا سرور پیغام اختصاصی دارد (مثل حالت مایگریشن)
                        if (json["Message"] != null)
                        {
                            GameLog.Log($"<color=green>SUCCESS:</color> {json["Message"]}");
                        }
                        else
                        {
                            GameLog.Log($"<color=green>SUCCESS:</color> {action} applied to {json["TargetLeaderboard"]}");
                        }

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
#endif
        }
    }
}

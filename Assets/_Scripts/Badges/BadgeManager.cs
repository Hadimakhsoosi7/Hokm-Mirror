using UnityEngine;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace Tetra
{
    public class BadgeManager : MonoBehaviour
    {
        public static BadgeManager Instance { get; private set; }

        public Dictionary<string, int> MyBadges { get; private set; } = new Dictionary<string, int>();

        private void Awake()
        {
            Instance = this;
        }

        // 🟢 این تابع اضافه شد: به محض لود شدن صحنه منو، خودش ریکوئست رو می‌فرسته
        private void Start()
        {
            // مطمئن میشیم که به سرور وصلیم و بعد چک می‌کنیم
            if (TetraServer.IsConnected)
            {
                Debug.Log("<color=white>[BadgeManager] صحنه منو لود شد. در حال بررسی بج‌های جدید...</color>");
                CheckAndClaimPendingBadges();
            }
        }

        public void CheckAndClaimPendingBadges()
        {
            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");
            if (entity == null) return;

            entity.RPC("CheckAndClaimBadges", (RPCCallBack cb) =>
            {
                // چاپ پاسخ سرور
                Debug.Log("<color=cyan>[Badge-Client] پاسخ خام سرور:</color> " + cb.Value);

                // چاپ گزارش مخفی سرور (برای خطایابی)
                if (TetraServer.ClientFlexData != null && TetraServer.ClientFlexData["Meta"] != null)
                {
                    string secretLog = TetraServer.ClientFlexData["Meta"]["LastBadgeDebug"].asString;
                    if (!string.IsNullOrEmpty(secretLog))
                    {
                        Debug.Log("<color=yellow>[Badge-Server-Log] گزارش مخفی سرور:</color> " + secretLog);
                    }
                }

                if (cb.Success && !string.IsNullOrEmpty(cb.Value))
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["Status"]?.ToString() == "Success")
                    {
                        JObject badgesJson = json["Badges"] as JObject;
                        MyBadges.Clear();

                        if (badgesJson != null)
                        {
                            if (TetraServer.ProfileFlexData["Badges"] == null)
                            {
                                TetraServer.ProfileFlexData["Badges"] = new FlexData();
                            }

                            foreach (var badge in badgesJson)
                            {
                                int badgeCount = badge.Value.Value<int>();
                                string badgeName = badge.Key;

                                MyBadges.Add(badgeName, badgeCount);
                                TetraServer.ProfileFlexData["Badges"][badgeName].asInt = badgeCount;
                            }

                            // اینجا می‌تونی یه رویداد (Event) صدا بزنی تا UI بج‌ها آپدیت بشه یا پاپ‌آپ جایزه نشون داده بشه
                        }
                    }
                }
            }, new FlexData());
        }
    }
}
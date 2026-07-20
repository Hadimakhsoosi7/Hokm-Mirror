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

        public void CheckAndClaimPendingBadges()
        {
            Entity entity = TetraServer.EntityManager.GetEntity("Leaderboard", "Manager");
            if (entity == null) return;

            entity.RPC("CheckAndClaimBadges", (RPCCallBack cb) =>
            {
                if (cb.Success && !string.IsNullOrEmpty(cb.Value))
                {
                    JObject json = JObject.Parse(cb.Value);
                    if (json["Status"]?.ToString() == "Success")
                    {
                        JObject badgesJson = json["Badges"] as JObject;
                        MyBadges.Clear();

                        if (badgesJson != null)
                        {
                            // 🟢 ایجاد مسیر بج‌ها در پروفایل لوکال اگر وجود نداشت
                            if (TetraServer.ProfileFlexData["Badges"] == null)
                            {
                                TetraServer.ProfileFlexData["Badges"] = new FlexData();
                            }

                            foreach (var badge in badgesJson)
                            {
                                int badgeCount = badge.Value.Value<int>();
                                string badgeName = badge.Key;

                                // ذخیره در دیکشنری
                                MyBadges.Add(badgeName, badgeCount);

                                // 🟢 تزریق مستقیم دیتا به پروفایل بازیکن برای نمایش در UI
                                TetraServer.ProfileFlexData["Badges"][badgeName].asInt = badgeCount;
                            }
                        }
                    }
                }
            }, new FlexData());
        }
    }
}
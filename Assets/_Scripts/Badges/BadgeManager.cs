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

        [SerializeField] private MonthlyPrizePanelUI monthlyPrizePanel;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (TetraServer.IsConnected)
            {
                //GameLog.Log("<color=white>[BadgeManager] صحنه منو لود شد. در حال بررسی بج‌های جدید...</color>");
                CheckAndClaimPendingBadges();
            }
        }

        public void CheckAndClaimPendingBadges()
        {
            Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Leaderboard, ServerEntities.Manager);
            if (entity == null) return;

            // Without the flag the server pays silently, so a scene without the panel still gets paid.
            FlexData requestData = new FlexData();
            requestData["PrizePanel"].asBool = monthlyPrizePanel != null;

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

                        }

                        if (monthlyPrizePanel != null)
                        {
                            monthlyPrizePanel.ShowIfAny(json["MonthlyPrizes"] as JArray);
                        }
                    }
                }
            }, requestData);
        }
    }
}

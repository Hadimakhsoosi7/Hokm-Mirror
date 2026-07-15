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
                            foreach (var badge in badgesJson)
                            {
                                MyBadges.Add(badge.Key, badge.Value.Value<int>());
                            }
                        }
                    }
                }
            }, new FlexData());
        }
    }
}
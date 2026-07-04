using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tetra
{
    [Serializable]
    public class BadgeDefinition
    {
        public string BadgeId;        // مثلا: Daily_1 یا Weekly_3
        public string DisplayName;    // مثلا: قهرمان روزانه
        public Sprite BadgeIcon;      // آیکون بج
        public Color FrameColor = Color.white; // رنگ قاب (اختیاری)
    }

    [CreateAssetMenu(fileName = "BadgeDatabase", menuName = "Tetra/Badge Database")]
    public class BadgeDatabase : ScriptableObject
    {
        public List<BadgeDefinition> Badges;

        // یک متد سریع برای پیدا کردن اطلاعات بج
        public BadgeDefinition GetBadge(string badgeId)
        {
            return Badges.Find(b => b.BadgeId == badgeId);
        }
    }
}
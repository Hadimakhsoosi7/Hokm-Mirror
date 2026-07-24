using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tetra
{
    public enum BadgePriority
    {
        Monthly = 1,
        Weekly = 2,
        Daily = 3,
        Normal = 4
    }

    [Serializable]
    public class BadgeDefinition
    {
        public string BadgeId;
        public string DisplayName;
        public Sprite BadgeIcon;
        public Color FrameColor = Color.white;

        public BadgePriority Priority = BadgePriority.Normal;
    }

    [CreateAssetMenu(fileName = "BadgeDatabase", menuName = "Tetra/Badge Database")]
    public class BadgeDatabase : ScriptableObject
    {
        public List<BadgeDefinition> Badges;

        public BadgeDefinition GetBadge(string badgeId)
        {
            return Badges.Find(b => b.BadgeId == badgeId);
        }
    }
}
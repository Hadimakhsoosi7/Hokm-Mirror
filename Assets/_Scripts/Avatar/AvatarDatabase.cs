using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "AvatarDatabase", menuName = "Game/Avatar Database")]
public class AvatarDatabase : ScriptableObject
{
    [Serializable]
    public struct AvatarEntry
    {
        public string key;      // "Avatar01", "Avatar36", ...
        public Sprite sprite;
    }

    public List<AvatarEntry> Avatars = new List<AvatarEntry>();

    public Sprite GetSprite(string key)
    {
        foreach (var entry in Avatars)
        {
            if (entry.key == key)
                return entry.sprite;
        }
        return null;
    }
}

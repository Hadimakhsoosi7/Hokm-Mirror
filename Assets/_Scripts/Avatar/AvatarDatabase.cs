using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "AvatarDatabase", menuName = "Game/Avatar Database")]
public class AvatarDatabase : ScriptableObject
{
    [Serializable]
    public struct AvatarEntry
    {
        public string key;
        public Sprite sprite;
        [Tooltip("Shown right after free avatars in the selection panel.")]
        public bool isNew;
    }

    public List<AvatarEntry> Avatars = new List<AvatarEntry>();

    private Dictionary<string, Sprite> _cache;

    private void BuildCache()
    {
        _cache = new Dictionary<string, Sprite>(Avatars.Count);
        foreach (var entry in Avatars)
        {
            if (!string.IsNullOrEmpty(entry.key) && !_cache.ContainsKey(entry.key))
                _cache[entry.key] = entry.sprite;
        }
    }

    public Sprite GetSprite(string key)
    {
        if (_cache == null)
            BuildCache();

        return _cache.TryGetValue(key, out var sprite) ? sprite : null;
    }

    private void OnValidate()
    {
        _cache = null;
    }
}

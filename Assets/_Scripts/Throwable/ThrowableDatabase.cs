using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "ThrowableDatabase", menuName = "Hokm/Throwable Database")]
public class ThrowableDatabase : ScriptableObject
{
    [System.Serializable]
    public class ThrowableItem
    {
        public string itemId;
        public string displayName;
        public Sprite icon;
        public GameObject flyPrefab;
        public GameObject hitEffect;
        public AudioClip hitSound; 
    }

    public List<ThrowableItem> items = new List<ThrowableItem>();

    public ThrowableItem GetItem(string id)
    {
        return items.Find(x => x.itemId == id);
    }
}
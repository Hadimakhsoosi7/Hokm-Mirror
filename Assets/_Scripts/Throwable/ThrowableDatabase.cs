using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "ThrowableDatabase", menuName = "Hokm/Throwable Database")]
public class ThrowableDatabase : ScriptableObject
{
    [System.Serializable]
    public class ThrowableItem
    {
        public string itemId;          // مثلا: Tomato, Egg, Kiss, Heart
        public string displayName;     // نام نمایشی برای UI
        public Sprite icon;            // آیکون برای نمایش در منوی خرید
        public GameObject flyPrefab;   // شیء یا افکتی که در هوا پرتاب می‌شود
        public GameObject hitEffect;   // افکتی که موقع برخورد به پروفایل پخش می‌شود
    }

    public List<ThrowableItem> items = new List<ThrowableItem>();

    public ThrowableItem GetItem(string id)
    {
        return items.Find(x => x.itemId == id);
    }
}
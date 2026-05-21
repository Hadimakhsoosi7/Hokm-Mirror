using UnityEngine;
using System;

[CreateAssetMenu(fileName = "QuickChatDatabase", menuName = "Hokm/Quick Chat Database")]
public class QuickChatDatabase : ScriptableObject
{
    [Serializable]
    public class ChatMessage
    {
        public int id;
        public string text;
    }

    [Serializable]
    public class ChatPack
    {
        public string packId;         // مثلاً "KalKal" یا "HokmBaz"
        public string packName;       // نام نمایشی برای UI
        public bool isPremium;        // آیا پولیه؟
        public int costCoins;         // قیمت سکه
        public int costCash;          // قیمت اسکناس
        public ChatMessage[] messages;// لیست پیام‌های این بسته
    }

    public ChatPack[] packs;

    // متد کمکی برای پیدا کردن متن پیام (از داخل تمام بسته‌ها)
    public string GetMessageText(int messageId)
    {
        foreach (var pack in packs)
        {
            foreach (var msg in pack.messages)
            {
                if (msg.id == messageId) return msg.text;
            }
        }
        return "...";
    }
}
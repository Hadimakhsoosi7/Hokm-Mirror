using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Hokm/Phone Account Texts")]
public sealed class PhoneAccountTexts : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("Original message used as a lookup key. Edit Text to change what players see.")]
        public string Key;
        [TextArea(2, 5)] public string Text;
    }

    public Entry[] Messages;

    public string Resolve(string key)
    {
        if (Messages != null)
            foreach (var entry in Messages)
                if (entry != null && entry.Key == key) return entry.Text;
        return key;
    }
}

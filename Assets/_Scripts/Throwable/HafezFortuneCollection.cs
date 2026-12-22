using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "HafezFortunes", menuName = "Hokm/Throwable/Hafez Fortune Collection")]
public class HafezFortuneCollection : ScriptableObject
{
    [Serializable]
    public sealed class Fortune
    {
        [Tooltip("Stable key shared by every client. Keep it when reordering entries.")]
        public string id = Guid.NewGuid().ToString("N");
        public string title;
        [TextArea(3, 12)] public string verse;
        [TextArea(2, 8)] public string interpretation;
        public string sourceUrl;
    }

    [Min(1f)] public float readingSeconds = 8f;
    [Min(1f)] public float secondsPerPage = 4f;
    public List<Fortune> fortunes = new List<Fortune>();

    public Fortune Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return fortunes == null ? null : fortunes.Find(f => f != null && f.id == id && !string.IsNullOrWhiteSpace(f.verse));
    }

    public bool TryPickRandomId(out string id)
    {
        id = null;
        if (fortunes == null) return false;
        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fortune in fortunes)
            if (fortune != null && IsValidId(fortune.id) && !string.IsNullOrWhiteSpace(fortune.verse) && seen.Add(fortune.id))
                candidates.Add(fortune.id);
        if (candidates.Count == 0) return false;
        id = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        return true;
    }

    public static bool IsValidId(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
        foreach (char c in id)
            if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                !(c >= '0' && c <= '9') && c != '-' && c != '_') return false;
        return true;
    }

    private void OnValidate()
    {
        if (fortunes == null) fortunes = new List<Fortune>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fortune in fortunes)
        {
            if (fortune == null) continue;
            if (!IsValidId(fortune.id) || !seen.Add(fortune.id))
            {
                fortune.id = Guid.NewGuid().ToString("N");
                seen.Add(fortune.id);
            }
        }
    }
}

using UnityEngine;

namespace AvrinGames.Palace
{
    /// <summary>Swap this out (PalaceController.Storage) to persist on a server later.</summary>
    public interface IPalaceStorage
    {
        PalaceSaveData Load();
        void Save(PalaceSaveData data);
    }

    public class PlayerPrefsPalaceStorage : IPalaceStorage
    {
        readonly string key;

        public PlayerPrefsPalaceStorage(string key) { this.key = key; }

        public PalaceSaveData Load()
        {
            string json = PlayerPrefs.GetString(key, null);
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<PalaceSaveData>(json); }
            catch (System.Exception e)
            {
                GameLog.LogWarning($"[Palace] Ignoring unreadable save: {e.Message}");
                return null;
            }
        }

        public void Save(PalaceSaveData data)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }
    }
}

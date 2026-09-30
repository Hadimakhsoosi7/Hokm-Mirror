using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Hokm.Clans
{
    public sealed class PlayerPrefsClanReadStore : IClanReadStore
    {
        public long Load(string accountId, string clanId) =>
            long.TryParse(PlayerPrefs.GetString(Key(accountId, clanId), "0"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out long value) ? value : 0;
        public void Save(string accountId, string clanId, long ticks)
        {
            PlayerPrefs.SetString(Key(accountId, clanId), ticks.ToString(CultureInfo.InvariantCulture));
            // Unity saves on application quit. The controller also flushes on pause.
        }
        private static string Key(string accountId, string clanId)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(accountId.Length + ":" + accountId + clanId));
                return "Hokm.Clan.Read." + System.BitConverter.ToString(bytes).Replace("-", "");
            }
        }
    }
}

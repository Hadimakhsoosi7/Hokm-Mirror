using System;
using System.Globalization;
using System.Text;

namespace AvrinGames.Palace
{
    public static class PalaceText
    {
        public static string Digits(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(c >= '0' && c <= '9' ? (char)('۰' + (c - '0')) : c);
            return sb.ToString();
        }

        public static string Digits(int n) => Digits(n.ToString(CultureInfo.InvariantCulture));

        /// <summary>Local time as a Solar Hijri date, e.g. ۱۴۰۵/۰۸/۱۴ ۱۰:۳۰</summary>
        public static string Date(long utcTicks)
        {
            var t = new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime();
            var pc = new PersianCalendar();
            return Digits($"{pc.GetYear(t)}/{pc.GetMonth(t):00}/{pc.GetDayOfMonth(t):00}  {t.Hour:00}:{t.Minute:00}");
        }
    }
}

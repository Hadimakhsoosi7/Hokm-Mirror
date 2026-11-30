<div dir="rtl" lang="fa">

# نصب استریک برد روزانهٔ حکم

کلاینت و ویجت اندروید در پروژه آماده‌اند. برای فعال شدن شمارش، دو مرحلهٔ زیر را روی سرور حکم‌باز انجام بده. کد کامل هر دو مرحله در همین فایل آمده است.

## ۱. ساخت Entity استریک

در پنل Tetra یک Entity با **Group = `Manager`** و **Name = `DailyWinStreak`** بساز. کل کد زیر را در اسکریپت آن بگذار، ذخیره کن و کامپایل بگیر.

<details dir="rtl">
<summary>کد کامل Entity استریک</summary>

<pre dir="ltr"><code>public class EntityCode
{
    private static readonly object Gate = new object();
    private static readonly System.Collections.Generic.Dictionary&lt;string, MatchReports&gt; Reports =
        new System.Collections.Generic.Dictionary&lt;string, MatchReports&gt;();
    private static System.DateTime nextCleanup;
    private static readonly System.DateTime Epoch =
        new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);

    private sealed class MatchReports
    {
        public readonly System.DateTime Created = System.DateTime.UtcNow;
        public readonly System.Collections.Generic.Dictionary&lt;int, System.Collections.Generic.Dictionary&lt;int, float&gt;&gt; Scores =
            new System.Collections.Generic.Dictionary&lt;int, System.Collections.Generic.Dictionary&lt;int, float&gt;&gt;();
    }

    // Called only by the eligible session&#x27;s runtime script, never by client RPC.
    public void ObserveFinish(TetraEngine.Runtime.GameSession session, TetraEngine.Runtime.SessionMember member)
    {
        if (session == null || string.IsNullOrEmpty(session.Id) || !IsHuman(member)) return;
        var scores = new System.Collections.Generic.Dictionary&lt;int, float&gt;();
        foreach (var team in session.Teams)
        {
            if (float.IsNaN(team.Score) || float.IsInfinity(team.Score) || team.Score &lt; 0 || scores.ContainsKey(team.Id))
                return;
            scores.Add(team.Id, team.Score);
        }

        lock (Gate)
        {
            var now = System.DateTime.UtcNow;
            if (now &gt;= nextCleanup)
            {
                var expired = new System.Collections.Generic.List&lt;string&gt;();
                foreach (var entry in Reports)
                    if (entry.Value.Created &lt; now.AddHours(-2)) expired.Add(entry.Key);
                foreach (string key in expired) Reports.Remove(key);
                nextCleanup = now.AddMinutes(5);
            }

            MatchReports reports;
            if (!Reports.TryGetValue(session.Id, out reports))
            {
                reports = new MatchReports();
                Reports.Add(session.Id, reports);
            }
            if (!reports.Scores.ContainsKey(member.PlayerId))
                reports.Scores.Add(member.PlayerId, scores);
            TrySettle(session, reports);
        }
    }

    private static void TrySettle(TetraEngine.Runtime.GameSession session, MatchReports reports)
    {
        var humans = new System.Collections.Generic.List&lt;TetraEngine.Runtime.SessionMember&gt;();
        foreach (var member in session.Memebers)
            if (IsHuman(member)) humans.Add(member);
        if (session.Teams.Count != 4 || humans.Count &lt; 2) return;

        System.Collections.Generic.Dictionary&lt;int, float&gt; result = null;
        foreach (var member in humans)
        {
            System.Collections.Generic.Dictionary&lt;int, float&gt; report;
            if (!reports.Scores.TryGetValue(member.PlayerId, out report) || report.Count != 4) return;
            if (result == null) result = report;
            else if (!SameScores(result, report)) return;
        }

        float highest = -1;
        foreach (float score in result.Values) highest = System.Math.Max(highest, score);
        int winningSeats = 0;
        foreach (float score in result.Values) if (score == highest) winningSeats++;
        if (winningSeats != 2 || highest &lt;= 0) return;

        var winners = new System.Collections.Generic.List&lt;User&gt;();
        bool humanOpponent = false;
        foreach (var member in humans)
        {
            float score;
            if (!result.TryGetValue(member.TeamId, out score)) return;
            if (score == highest) winners.Add(member.User);
            else humanOpponent = true;
        }
        if (!humanOpponent || winners.Count == 0) return;

        Reports.Remove(session.Id);
        System.DateTime day = IranDay(System.DateTime.UtcNow);
        foreach (User winner in winners)
            Record(winner, day);
    }

    private static bool IsHuman(TetraEngine.Runtime.SessionMember member)
    {
        return member != null &amp;&amp; !member.IsGiveup &amp;&amp; member.User != null &amp;&amp; !member.User.IsBot
            &amp;&amp; !string.IsNullOrEmpty(member.User.Id);
    }

    private static bool SameScores(System.Collections.Generic.Dictionary&lt;int, float&gt; first,
        System.Collections.Generic.Dictionary&lt;int, float&gt; second)
    {
        foreach (var item in first)
        {
            float score;
            if (!second.TryGetValue(item.Key, out score) || item.Value != score) return false;
        }
        return true;
    }

    private static void Record(User user, System.DateTime day)
    {
        System.DateTime lastDay;
        int count;
        Read(user, out lastDay, out count);
        if (lastDay &gt;= day) return;
        int updated = lastDay == day.AddDays(-1) ? (count == int.MaxValue ? count : count + 1) : 1;
        user.ServerFlexData[&quot;DailyWinStreak&quot;][&quot;State&quot;].asString =
            day.ToString(&quot;yyyy-MM-dd&quot;, System.Globalization.CultureInfo.InvariantCulture) + &quot;|&quot; +
            updated.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    [RPC]
    public void GetState(RPCResponse response, User user, FlexData request)
    {
        var now = System.DateTime.UtcNow;
        var day = IranDay(now);
        System.DateTime lastDay;
        int count;
        lock (Gate) Read(user, out lastDay, out count);

        bool wonToday = lastDay == day;
        bool hadStreak = count &gt; 0;
        long expires = hadStreak ? UnixMs(lastDay.AddDays(2).AddMinutes(-270)) : 0L;
        if (!wonToday &amp;&amp; lastDay != day.AddDays(-1)) count = 0;
        response.Echo(new Newtonsoft.Json.Linq.JObject
        {
            { &quot;Status&quot;, &quot;Success&quot; },
            { &quot;Count&quot;, count },
            { &quot;HadStreak&quot;, hadStreak },
            { &quot;WonToday&quot;, wonToday },
            { &quot;ServerUnixMs&quot;, UnixMs(now) },
            { &quot;NextDayUnixMs&quot;, UnixMs(day.AddDays(1).AddMinutes(-270)) },
            { &quot;ExpiresUnixMs&quot;, expires }
        });
    }

    private static void Read(User user, out System.DateTime day, out int count)
    {
        string[] fields = user.ServerFlexData[&quot;DailyWinStreak&quot;][&quot;State&quot;].asStringDef(&quot;&quot;).Split(&#x27;|&#x27;);
        if (fields.Length != 2 || !System.DateTime.TryParseExact(fields[0], &quot;yyyy-MM-dd&quot;,
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out day)
            || !int.TryParse(fields[1], out count) || count &lt; 1)
        {
            day = System.DateTime.MinValue;
            count = 0;
        }
    }

    private static System.DateTime IranDay(System.DateTime utc) { return utc.AddMinutes(270).Date; }
    private static long UnixMs(System.DateTime value) { return (long)(value - Epoch).TotalMilliseconds; }
}</code></pre>

</details>

[فایل جداگانهٔ Entity](./Manager_DailyWinStreak.cs)

## ۲. اتصال به پایان مسابقهٔ حکم

- در اسکریپت نشست میزهای آنلاین عادی حکم، متد زیر را اضافه کن. اگر `OnMemberSentFinished` از قبل وجود دارد، بخش `try/catch` را در همان متد ادغام کن و از نام پارامترهای همان متد استفاده کن.
- کلیدهای میز حکم در کلاینت `main`، `match_table_1_v2`، `match_table_2_v2`، `match_table_3` و `match_table_4` هستند. اگر قالب نشست بین حکم و بازی دوستانه یا مدهای دیگر مشترک است، برای میزهای حکم قالب جدا تعیین کن یا اجرای هوک را با شناسهٔ حالتی محدود کن که از تنظیمات میز روی سرور می‌آید.
- تغییر لازم در این مرحله فقط در اسکریپت نشست است. مسیر پاداش `ClaimMatchReward` و ساختار دیتابیس به تغییری نیاز ندارند.

<details dir="rtl">
<summary>کد کامل هوک پایان مسابقه</summary>

<pre dir="ltr"><code>public void OnMemberSentFinished(TetraEngine.Runtime.GameSession session, TetraEngine.Runtime.SessionMember member)
{
    try
    {
        if (member == null || member.User == null || member.User.IsBot || member.IsGiveup) return;
        var manager = member.User.GetEntity(&quot;DailyWinStreak&quot;, &quot;Manager&quot;);
        if (manager != null) manager.Invoke(&quot;ObserveFinish&quot;, new object[] { session, member });
    }
    catch (System.Exception exception)
    {
        TetraEngine.Runtime.Debug.Log(&quot;Daily win streak settlement failed: &quot; + exception.Message);
    }
}</code></pre>

</details>

[فایل جداگانهٔ هوک](./Session_OnMemberSentFinished.cs)

## ۳. بررسی بعد از نصب روی سرور

با دو حساب واقعی در تیم‌های مقابل یک مسابقهٔ عادی کامل انجام بده. هوک `OnMemberSentFinished` باید گزارش‌های طرفین را پیش از بسته‌شدن نشست دریافت کند. در مرجع Tetra، `OnFinishedGame` می‌تواند با اولین گزارش اجرا شود و نقطهٔ اتصال این ویژگی `OnMemberSentFinished` است.

برای خواندن وضعیت همان حساب، روی Entity جدید RPC با نام `GetState` را صدا بزن و نتیجه را با این جدول مقایسه کن.

| وضعیت | نتیجهٔ مورد انتظار |
| --- | --- |
| اولین برد حساب | `Count = 1` و `WonToday = true` |
| برد دوم در همان روز | شمارنده ثابت می‌ماند |
| اولین برد فردای یک روزِ موفق | شمارنده یک واحد افزایش پیدا می‌کند |
| گذشتن یک روز کامل بدون برد | شمارنده در خواندن بعدی صفر می‌شود و برد بعدی استریک را از یک شروع می‌کند |
| حریف فقط بات است یا گزارش‌ها به توافق نمی‌رسند | برد برای استریک ثبت نمی‌شود |

مرز روز ساعت **۰۰:۰۰ ایران** است. تاریخ آخرین برد و شمارنده در `ServerFlexData.DailyWinStreak.State` همان حساب ذخیره می‌شوند. ثبت برد به توافق گزارش‌های بازیکنان واقعیِ منصرف‌نشده در دو طرف وابسته است. این مسیر اجرای قوانین بازی روی سرور را بازسازی نمی‌کند.

## کلاینت و بیلد بعدی

بازی بعد از ورود، برگشت به برنامه و پایان مسابقه `GetState` را می‌خواند و ویجت را تازه می‌کند. در نخستین بیلد اندروید، طرح `Daily Win Widget.asset` و ثبت ویجت به خروجی همان شاخه اضافه می‌شوند. برای شاخه‌های دیگر هم همین تغییرات کلاینت و فایل طرح را منتقل کن. ویرایش دستی Manifest لازم نیست.

اسکریپت‌های سرور با کتابخانه‌های مرجع Tetra کامپایل شدند. مسیر واقعی گزارش‌ها روی سرور و ویجت روی گوشی هنوز بررسی نشده‌اند.

</div>

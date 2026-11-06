using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TetraEngine.Runtime;
using TetraEngine.Data;


// Bulk-sync the Tetra swear word list.
// Edit ROOTS / EXACT / REMOVE below, then save the live script (it runs on startup).
//
// How the engine matches (from TetraGameServerEngine.dll, SwearWordManager.CheckText):
//  - text: NormalLang (drops ـ _ * . ; ك->ک ; ي/ى/ﯼ->ی ; ة->ه), collapses repeated chars, lower-case
//  - split into whole words; a list entry matches only as WHOLE word(s), never as a substring
//  - list words are NOT collapsed, so "pussy" never matched. This script collapses them for you.
//  - words added from the panel only go live after a server restart; this script also
//    reloads the in-memory list so changes apply immediately.
public class SwearWordSync : LiveScript
{
    // Roots: each line also gets the SAFE_SUFFIXES appended (کیر -> کیرم، کیرت، کیرتو ...).
    // Only put words here whose suffixed forms are never normal Persian words.
    const string ROOTS = @"
کیر
کیری
کون
کونی
کونده
کسکش
کصکش
کسخل
کصخل
کسخول
کسشر
کصشر
کسشعر
کصشعر
کسده
کسننه
کسعمه
کسخواهر
کسمادر
کیرخور
کونکش
جنده
جاکش
قحبه
مادرجنده
مادرقحبه
پدرسگ
حرومزاده
حرامزاده
حرومی
دیوث
بیناموس
بیشرف
لاشی
گاییدم
بگام
گاییدمت
جق
جقی
اوبی
پستون
عرزشی
سکس
سکسی
فاک
kir
kiri
kos
koskesh
kosakesh
koskhol
jende
jakesh
ghahbe
madarjende
madarghahbe
haromzade
dayus
bisharaf
lashi
gaeidam
gayidam
jagh
jaghi
fuck
fucker
fucking
motherfucker
bitch
whore
slut
bastard
dick
pussy
cunt
asshole
";

    // Exact entries (no suffixes). Multi-word phrases are allowed (matched as consecutive words).
    const string EXACT = @"
کوس
جاکشی
کسکشی
کصکشی
کونکشی
گاییدن
گاییده
بگا
kir to
kiram to
kos nanat
kos kesh
koonde
koonkesh
kirkhor
کس کش
کص کش
کس خل
کس شر
کس ننت
کس ننه
کس عمت
کس خواهرت
کس مادرت
کیرم تو
کیر تو
کیرم دهنت
کون لق
مادر جنده
مادر قحبه
بی ناموس
بی شرف
حروم زاده
حرام زاده
ننه جنده
خواهر جنده
میکنمت
میگامت
میگام
گاییدی
بگایی
تخم سگ
تخمسگ
shit
porn
sex
sexy
fck
fuk
wtf
stfu
خامنه‌ای
خامنهای
خامنه ای
خمینی
رئیسی
رییسی
پزشکیان
روحانی
احمدی‌نژاد
احمدینژاد
احمدی نژاد
پهلوی
رضا پهلوی
رضاشاه
جاوید شاه
جاویدشاه
زن زندگی آزادی
زن زندگی ازادی
مرگ بر
مرگ بر دیکتاتور
مرگ بر خامنه‌ای
مرگ بر آمریکا
مرگ بر اسرائیل
جمهوری اسلامی
جمهوری اخوندی
آخوند
اخوند
آخوندها
اخوندا
حکومت آخوندی
دیکتاتور
براندازی
انقلاب
اغتشاش
اغتشاشگر
منافقین
مجاهدین خلق
رجوی
سپاه
بسیجی
گشت ارشاد
مهسا امینی
حجاب اجباری
khamenei
khomeini
pahlavi
";

    // Removed from the DB list (exact text as stored). Common words / dead entries.
    const string REMOVE = @"
Ass
تست
test
شاه
کس
bokon
فاکت
مامانتو
خارتو
خوارتون
جیش
کسکس
خواهرتو
مادرتونو
مادرتو
";

    // Suffixes appended to ROOTS. Short, safe ones only.
    static readonly string[] SAFE_SUFFIXES = { "م", "ت", "ش", "تو", "مو", "شو", "مون", "تون", "شون", "ها", "های", "ای", "ه", "ا", "و" };
    static readonly string[] LATIN_SUFFIXES = { "s", "e", "am", "et", "esh", "eto", "i" };

    const bool EXPORT_LIST = true; // writes the final list next to TetraServer.exe

    static readonly Regex Collapse = new Regex(@"(.)(?<=\1\1)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public override void OnStartup()
    {
        Debug.Log("SwearWordSync started");
        Run();
    }

    public override void OnDestroy() { }

    // Copy of TetraEngine.Utility.NormalLang (TetraUtility.dll is not referenced by live scripts).
    static string NormalLang(string input)
    {
        if (input == null) return null;
        return input.Replace("\u0640", "").Replace("_", "").Replace("*", "").Replace(".", "")
            .Replace("\u0643", "\u06A9").Replace("\u064A", "\u06CC").Replace("\uFBFC", "\u06CC")
            .Replace("\u0649", "\u06CC").Replace("\u0629", "\u0647");
    }

    static string Key(string w)
    {
        // Same pipeline the engine applies to chat text, so the entry can actually match.
        string s = NormalLang(w ?? "").Trim();
        s = Collapse.Replace(s, string.Empty);
        return Regex.Replace(s, @"\s+", " ").ToLowerInvariant();
    }

    static List<string> Lines(string block)
    {
        var result = new List<string>();
        foreach (string raw in block.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string x = raw.Trim();
            if (x.Length > 0 && !x.StartsWith("//")) result.Add(x);
        }
        return result;
    }

    const string ZWNJ = "\u200C";

    static List<string> Variants(string w)
    {
        var result = new List<string> { w };
        if (w.IndexOf(ZWNJ, StringComparison.Ordinal) >= 0)
        {
            result.Add(w.Replace(ZWNJ, " "));
            result.Add(w.Replace(ZWNJ, ""));
        }
        return result;
    }

    static HashSet<string> BuildWanted()
    {
        var wanted = new HashSet<string>();
        foreach (string root in Lines(ROOTS))
        {
            bool latin = root.All(c => c < 128);
            wanted.Add(Key(root));
            foreach (string suf in latin ? LATIN_SUFFIXES : SAFE_SUFFIXES)
                wanted.Add(Key(root + suf));
        }
        foreach (string w in Lines(EXACT))
            foreach (string v in Variants(w))
                wanted.Add(Key(v));
        wanted.RemoveWhere(k => k.Length < 3); // never block 1-2 letter words
        return wanted;
    }

    // Engine model/ids use MongoDB types that live scripts can't reference, so use reflection.
    static object Get(object o, string prop) { return o.GetType().GetProperty(prop).GetValue(o, null); }
    static void Set(object o, string prop, object v) { o.GetType().GetProperty(prop).SetValue(o, v, null); }

    async void Run()
    {
        try
        {
            const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            Type mgrType = typeof(TetraEngine.Runtime.User).Assembly.GetType("TetraEngine.Manager.SwearWordManager");
            object mgr = mgrType.GetProperty("Instance", ANY).GetValue(null, null);
            var live = (System.Collections.IList)mgrType.GetField("SwearWords", ANY).GetValue(mgr);
            MethodInfo addMethod = mgrType.GetMethod("AddSwearWord");
            MethodInfo removeMethod = mgrType.GetMethod("RemoveSwearWord");
            Type modelType = live.GetType().GetGenericArguments()[0];

            var snapshot = new List<object>();
            lock (live) foreach (object m in live) snapshot.Add(m);

            var removeKeys = new HashSet<string>(Lines(REMOVE).Select(Key));
            int removed = 0, added = 0;

            // 1) Remove unwanted entries, duplicates and entries the engine can never match.
            var seen = new HashSet<string>();
            foreach (object m in snapshot)
            {
                string word = (string)Get(m, "Word") ?? "";
                string k = Key(word);
                bool dead = removeKeys.Contains(k) || !seen.Add(k) || k != word.ToLowerInvariant().Trim();
                if (!dead) continue;
                await (Task)removeMethod.Invoke(mgr, new object[] { Get(m, "_id") });
                lock (live) live.Remove(m);
                removed++;
            }

            // 2) Add missing entries (stored already normalized/collapsed).
            var existing = new HashSet<string>();
            lock (live) foreach (object m in live) existing.Add(Key((string)Get(m, "Word")));
            foreach (string k in BuildWanted())
            {
                if (existing.Contains(k) || removeKeys.Contains(k)) continue;
                await (Task)addMethod.Invoke(mgr, new object[] { k, 1 });
                // AddSwearWord only writes to the DB; make it live now.
                object model = Activator.CreateInstance(modelType);
                Set(model, "Word", k);
                Set(model, "Weight", 1);
                Set(model, "DateTime", DateTime.UtcNow);
                lock (live) live.Add(model);
                existing.Add(k);
                added++;
            }

            int total;
            var all = new List<string>();
            lock (live) { foreach (object m in live) all.Add((string)Get(m, "Word")); total = live.Count; }

            if (EXPORT_LIST)
            {
                all.Sort(StringComparer.Ordinal);
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SwearWords_export.txt");
                File.WriteAllLines(path, all.ToArray());
                Debug.Log("SwearWordSync export: " + path);
            }

            Debug.Log("SwearWordSync done. added=" + added + " removed=" + removed + " total=" + total);
        }
        catch (Exception e)
        {
            Debug.Log("SwearWordSync failed: " + e);
        }
    }
}

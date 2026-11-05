using Hokm;

/// <summary>
/// Tutorial rounds of the free competition modes, played in the real game scene.
/// Player indexes: 0 = player, 1 and 3 = opponents, 2 = partner. Trick cards are given by index.
/// Every scripted card follows suit with the full hands below; the director logs an error if not.
/// After the scripted tricks the player plays freely with a hand strong enough to win.
/// </summary>
public static class TutorialScripts
{
    private const string FreeHint = "حالا بقیه‌ی راند را خودت بازی کن! کارت‌هایی که نمی‌توانی بازی کنی کم‌رنگ هستند.";

    public static TutorialScript Get(string modeName)
    {
        switch (modeName)
        {
            case TarneebRules.ModeName: return Tarneeb();
            case ShelemRules.ModeName: return Shelem();
            case CoupRules.ModeName: return Coup();
            case UpsideRules.ModeName: return Upside();
            case TreasureRules.ModeName: return Treasure();
            case ThunderRules.ModeName: return Thunder();
            default: return null;
        }
    }

    // ---------- Tarneeb ----------

    private static TutorialScript Tarneeb()
    {
        return new TutorialScript(TarneebRules.ModeName)
            .Start(0)
            .Hand(0, "AS KS QS JS 10S KH QH 3C 2C AD KD QD JD")
            .Hand(1, "3S 4S AH 3H 5H QC JC 10C 9C 6D 5D 4D 3D")
            .Hand(2, "9S 8S 7S 6S 2H JH 10H AC KC 10D 9D 8D 7D")
            .Hand(3, "5S 2S 4H 6H 7H 8H 9H 4C 5C 6C 7C 8C 2D")
            .Intro(
                "به آموزش ترنیب خوش آمدی! تو پایین میز هستی و یارت روبه‌رویت نشسته است.",
                "در ترنیب اول همه‌ی ۱۳ کارت پخش می‌شود و بعد حاکم با مزایده انتخاب می‌شود.",
                "هر کس عددی بین ۷ تا ۱۳ می‌گوید؛ یعنی قول می‌دهد تیمش حداقل همین تعداد دست را ببرد. کسی که پاس بدهد تا آخر مزایده بیرون می‌ماند.")
            .Bids(
                "حریف ۸ گفت. تو ۹ بگو تا حاکم شوی!",
                "تو با ۹ برنده‌ی مزایده شدی. حالا تیمت باید حداقل ۹ دست از ۱۳ دست را ببرد.",
                1, 7, 2, Auction.PassBid, 3, 8, 0, 9, 1, Auction.PassBid, 3, Auction.PassBid)
            .Trump(Suit.Spades, "برنده‌ی مزایده حکم را انتخاب می‌کند. پیک را حکم کن؛ بیشتر پیک‌ها دست توست.")
            .Trick("AS", "3S", "7S", "5S", "آس پیک را بازی کن؛ آس حکم را هیچ کارتی نمی‌برد.",
                before: "بازی کارت‌ها مثل حکم است: باید از خال زمین پیروی کنی. حاکم اول بازی می‌کند.")
            .Trick("KH", "AH", "2H", "4H", "شاه دل را بازی کن.",
                after: "حریف با آس دل برد. اشکالی ندارد؛ هنوز وقت داری.")
            .Trick("3C", "QC", "AC", "4C", "حریف گشنیز آمده و باید از خال زمین پیروی کنی. ۳ گشنیز را بینداز؛ یارت با آس برد.")
            .FreePlay("اگر تیمت به ۹ دست برسد، به تعداد دست‌هایش امتیاز می‌گیرد؛ وگرنه ۹ امتیاز منفی می‌شود.\n" + FreeHint)
            .Win("آفرین! ترنیب را یاد گرفتی.\nمزایده بده، حکم را انتخاب کن و به قولت برس!");
    }

    // ---------- Shelem ----------

    private static TutorialScript Shelem()
    {
        return new TutorialScript(ShelemRules.ModeName)
            .Start(0)
            .Hand(0, "AS KS QS JS 10S AH KH AD KD AC KC 2H")
            .Hand(1, "5S 4S JH 9H 8H 5H 8D 7D 6D 9C 8C 7C")
            .Hand(2, "9S 8S 7S 6S 10H QH QD JD 9D 10C QC JC")
            .Hand(3, "3S 2S 7H 6H 4H 5D 3D 2D 6C 4C 3C 2C")
            .Kitty("10D 5C 3H 4D")
            .Intro(
                "به آموزش شلم خوش آمدی! در شلم هدف جمع کردن امتیاز است، نه فقط بردن دست.",
                "امتیازها: هر آس و هر ۱۰، ده امتیاز؛ هر ۵، پنج امتیاز؛ و هر دستی که ببری پنج امتیاز. جمع امتیاز یک راند ۱۶۵ است.",
                "به هر بازیکن ۱۲ کارت می‌رسد و ۴ کارت وسط می‌ماند. بعد مزایده از ۱۰۰ تا ۱۶۵ با گام ۵ شروع می‌شود.")
            .Bids(
                "حریف ۱۰۵ گفت. تو ۱۲۰ بگو؛ یعنی قول می‌دهی تیمت حداقل ۱۲۰ امتیاز جمع کند.",
                "تو برنده‌ی مزایده شدی! ۴ کارت وسط میز به دستت اضافه می‌شود.",
                1, 100, 2, Auction.PassBid, 3, 105, 0, 120, 1, Auction.PassBid, 3, Auction.PassBid)
            .Discard("10D 5C 2H 3H",
                "۴ کارت را کنار بگذار: ۱۰ خشت، ۵ گشنیز، ۲ دل و ۳ دل. امتیاز کارت‌های کنار گذاشته مال تیم توست، پس ۱۰ و ۵ را این‌جا امن کن.",
                "کارت‌های کنار گذاشته ۱۵ امتیاز دارند و به اندازه‌ی یک دست هم ۵ امتیاز حساب می‌شوند: ۲۰ امتیاز برای تیم تو.")
            .Trump(Suit.Spades, "پیک را حکم کن.")
            .Trick("AS", "5S", "9S", "2S", "آس پیک را بازی کن.",
                after: "این دست ۵ امتیاز دست، ۱۰ امتیاز آس و ۵ امتیاز پنج داشت: ۲۰ امتیاز!")
            .Trick("AH", "JH", "10H", "4H", "آس دل را بازی کن.",
                after: "یارت ۱۰ دل را زیر آس تو انداخت تا امتیازش مال تیم شود: ۲۵ امتیاز!")
            .FreePlay("اگر تیمت به ۱۲۰ برسد همه‌ی امتیازش را می‌گیرد؛ وگرنه ۱۲۰ امتیاز منفی می‌شود.\n" + FreeHint)
            .Win("آفرین! شلم را یاد گرفتی.\nامتیاز جمع کن، کارت وسط را بردار و درست کنار بگذار!");
    }

    // ---------- Coup ----------

    private static TutorialScript Coup()
    {
        return new TutorialScript(CoupRules.ModeName)
            .Start(0)
            .Hand(0, "AH KH QH JH AS KS QS JC QC AD 9D 8D 7D")
            .Hand(1, "3H 7H 4D 5D 6D 10D 7C 9C 3C 7S 6S 5S 4S")
            .Hand(2, "6H 2H 10H 9H 8H AC KC 2C 10C JS 10S 9S 8S")
            .Hand(3, "4H 5H KD QD JD 3D 2D 8C 6C 5C 4C 3S 2S")
            .Intro(
                "به آموزش کودتا خوش آمدی! کودتا همان حکم است، با این فرق که حکم وسط بازی می‌تواند عوض شود.",
                "تو حاکم هستی و اول ۵ کارت می‌گیری تا حکم را انتخاب کنی.")
            .Trump(Suit.Hearts, "دل را حکم کن.")
            .Trick("AH", "3H", "6H", "4H", "آس دل را بازی کن.")
            .Trick("9D", "4D", "2H", "KD", "۹ خشت را بازی کن.",
                after: "یارت خشت نداشت و با حکم (دل) برید. قانون بریدن: خالی که زمین آمده بود، یعنی خشت، حکم جدید شد!",
                before: "حالا قانون اول کودتا را ببین.")
            .Trick("JC", "7C", "2C", "8C", "سرباز گشنیز را بازی کن. اگر دست با سرباز برده شود، خال سرباز حکم می‌شود!",
                after: "دست را با سرباز بردی، پس گشنیز حکم جدید شد! اگر بریدن و سرباز در یک دست باشند، سرباز مهم‌تر است.")
            .FreePlay("همیشه حکم فعلی را نگاه کن و قبل از بریدن فکر کن؛ شاید حکم را به نفع حریف عوض کنی! اولین تیمی که ۷ دست ببرد برنده است.\n" + FreeHint)
            .Win("آفرین! کودتا را یاد گرفتی.\nبا بریدن یا سرباز، حکم را به نفع تیمت عوض کن!");
    }

    // ---------- Upside ----------

    private static TutorialScript Upside()
    {
        return new TutorialScript(UpsideRules.ModeName)
            .Start(0)
            .Hand(0, "KH AH 8H QD 5D 3D 10C 2C 6C 2S 4S 6S 8S")
            .Hand(1, "3H 5H QH 2D KD JD 10D 5C AC QC 9S 10S JS")
            .Hand(2, "9H 7H 4H 8D AD 6D KC 4C 9C 7C 3S 5S 7S")
            .Hand(3, "2H 6H 10H JH 4D 9D 7D 3C JC 8C QS KS AS")
            .Intro(
                "به دنیای وارونه خوش آمدی! این مود سه قانون ویژه دارد: حاکم کور، انقلاب و شعله.",
                "حاکم کور: حاکم باید بدون دیدن کارت‌هایش حکم را انتخاب کند. تو حاکم هستی!")
            .Trump(Suit.Spades, "کارت‌هایت پشت‌ورو است! بدون دیدن آن‌ها پیک را حکم کن.",
                "انقلاب: ترتیب کارت‌ها برعکس است! ۲ قوی‌ترین و آس ضعیف‌ترین کارت است، حتی در حکم.")
            .Trick("KH", "3H", "9H", "2H", "شاه دل را بازی کن و ببین چه می‌شود.",
                after: "در دنیای وارونه شاه ضعیف است؛ حریف با ۲ دل برد!")
            .Trick("QD", "2D", "8D", "4D", "بی‌بی خشت را بینداز.",
                after: "باز هم کارت کوچک‌تر برد.")
            .Trick("10C", "5C", "KC", "3C", "۱۰ گشنیز را بینداز.",
                after: "حریف ۳ دست جلو افتاد.")
            .Flame("AH AD",
                "شعله: وقتی تیمی ۳ دست عقب بیفتد، یک بار در هر راند به هر بازیکنش یک کارت شعله‌ور می‌رسد که قوی‌ترین کارت خالش می‌شود! آس دل تو و آس خشت یارت شعله‌ور شدند.")
            .Trick("AH", "5H", "7H", "6H", "آس دل شعله‌ور را بازی کن؛ حالا قوی‌ترین دل است!")
            .FreePlay("حالا جبران کن! یادت باشد کارت کوچک‌تر قوی‌تر است و پیک‌های کوچک دست تیم توست. اولین تیمی که ۷ دست ببرد برنده است.\n" + FreeHint)
            .Win("آفرین! دنیای وارونه را یاد گرفتی.\nکارت کوچک قوی است و شعله وقتی عقب هستی نجاتت می‌دهد!");
    }

    // ---------- Treasure ----------

    private static TutorialScript Treasure()
    {
        return new TutorialScript(TreasureRules.ModeName)
            .Start(0)
            .Hand(0, "AD JD 9D QH 2C 10C 6C AS KS QS JS 10S 9S")
            .Hand(1, "KD 2D 4D 3H 4H 6H 5C 4C 8C 5S 4S 3S 2S")
            .Hand(2, "3D 10D 8D 6D 5H AH 9H 3C JC KC 8S 7S 6S")
            .Hand(3, "5D 7D QD KH JH 10H 8H 7H 2H AC 7C 9C QC")
            .Treasure("KD 10C", "QH", 4)
            .Intro(
                "به گنج و بمب خوش آمدی! این‌جا راند با امتیاز تمام می‌شود: اولین تیمی که ۷ امتیاز جمع کند راند را می‌برد.",
                "اول هر راند اعلام می‌شود:\n• هر دست ۱ امتیاز\n• هر کارت ستاره +۱\n• کارت بمب −۲\n• دست طلایی +۲",
                "در این راند ستاره‌ها شاه خشت و ۱۰ گشنیز هستند، بمب بی‌بی دل است و دست چهارم طلایی است.")
            .Trump(Suit.Diamonds, "تو حاکم هستی. خشت را حکم کن.")
            .Trick("AD", "KD", "3D", "5D", "آس خشت را بازی کن.",
                after: "حریف ستاره را زیر آس تو انداخت! ۱ امتیاز دست + ۱ امتیاز ستاره = ۲ امتیاز.")
            .Trick("2C", "5C", "3C", "AC", "۲ گشنیز را بینداز.")
            .Trick("QH", "3H", "5H", "KH", "تنها دلت بمب است. بمب را در دستی بینداز که حریف می‌برد!",
                after: "بمب در دست حریف افتاد: ۱ − ۲ = −۱. امتیاز این دست برای حریف منفی شد!")
            .Trick("10C", "4C", "JC", "7C", "این دست طلایی است. ۱۰ گشنیز (ستاره) را بینداز؛ یارت با سرباز می‌برد.",
                after: "دست طلایی با ستاره: ۱ + ۱ + ۲ = ۴ امتیاز برای تیم تو!")
            .Trick("JD", "2D", "10D", "7D", "سرباز خشت را بازی کن تا به ۷ امتیاز برسی.")
            .FreePlay("اولین تیمی که به ۷ امتیاز برسد برنده است.\n" + FreeHint)
            .Win("آفرین! گنج و بمب را یاد گرفتی.\nستاره‌ها را جمع کن و بمب را به حریف بده!");
    }

    // ---------- Thunder ----------

    private static TutorialScript Thunder()
    {
        return new TutorialScript(ThunderRules.ModeName)
            .Start(0)
            .Hand(0, "AH 9H KH QH KS QS JS 10C AD KD")
            .Hand(1, "6H 8H AS 10S 9C 7C 5D 6D 7D 9D")
            .Hand(2, "10H JH 5S 6S AC KC QC QD JD 10D")
            .Hand(3, "7H 5H 8S 9S 7S 6C 8C 5C JC 8D")
            .Intro(
                "به رعد و برق خوش آمدی! یک حکم سریع که راند با امتیاز تمام می‌شود.",
                "ده‌کارتی: کارت‌های ۲، ۳ و ۴ حذف شده‌اند. هر بازیکن ۱۰ کارت دارد و اولین تیمی که ۶ امتیاز بگیرد راند را می‌برد.",
                "سرعت: در بازی واقعی برای هر کارت فقط ۶ ثانیه وقت داری! هر دست ۱ امتیاز دارد و اگر یک ۱۰ در آن باشد ۱ امتیاز اضافه.",
                "در این آموزش وقتت تمام نمی‌شود؛ با خیال راحت یاد بگیر.")
            .Trump(Suit.Hearts, "تو حاکم هستی. دل را حکم کن.")
            .Trick("AH", "6H", "10H", "7H", "آس دل را بازی کن.",
                after: "یارت ۱۰ دل را زیر آس تو انداخت: ۱ + ۱ = ۲ امتیاز!")
            .Trick("KS", "AS", "5S", "8S", "شاه پیک را بازی کن.")
            .Trick("10C", "9C", "AC", "6C", "یارت با آس گشنیز برد. ۱۰ گشنیز را زیرش بینداز تا امتیاز بیشتری بگیرید!")
            .Trick("AD", "5D", "QD", "8D", "آس خشت را بازی کن.")
            .Trick("9H", "8H", "JH", "5H", "۹ دل را بازی کن تا به ۶ امتیاز برسید.")
            .FreePlay("اولین تیمی که ۶ امتیاز بگیرد برنده است.\n" + FreeHint)
            .Win("آفرین! رعد و برق را یاد گرفتی.\nسریع بازی کن و ۱۰ها را در دست تیمت بینداز!");
    }
}

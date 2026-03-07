using UnityEngine;

namespace CardGame.Core
{
    public enum Suit { Spades, Clubs, Diamonds, Hearts }
    public enum Rank
    {
        Two = 2, Three, Four, Five, Six, Seven, Eight, Nine, Ten,
        Jack, Queen, King, Ace
    }

    [System.Serializable]
    public struct CardData
    {
        // آیدی مخصوص شبکه (عددی بین 0 تا 51)
        public int NetworkId;

        public Suit suit;
        public Rank rank;

        // کانستراکتور اول: ساخت کارت با دادن خال و عدد (مثل قبل)
        // اما این بار خودش آیدی شبکه را محاسبه می کند
        public CardData(Suit s, Rank r)
        {
            suit = s;
            rank = r;
            // فرمول ریاضی برای تبدیل خال و عدد به یک آیدی یکتا
            NetworkId = ((int)s * 13) + ((int)r - 2);
        }

        // کانستراکتور دوم (جدید برای شبکه): 
        // وقتی سرور فقط یک عدد می فرستد، کارت خودش می فهمد چه خالی و چه عددی است
        public CardData(int networkId)
        {
            NetworkId = networkId;
            // برعکس کردن فرمول بالا
            suit = (Suit)(networkId / 13);
            rank = (Rank)((networkId % 13) + 2);
        }

        public override string ToString() => $"{rank} of {suit} (ID: {NetworkId})";
    }
}

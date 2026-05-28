using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;
using Hokm;

public enum BotDifficulty
{
    Easy,
    Medium,
    Hard
}

public partial class HokmGameSession
{
    [Header("=== Bot Settings ===")]
    [SerializeField] private float botMinDelay = 0.8f;
    [SerializeField] private float botMaxDelay = 2.0f;
    [SerializeField] private BotDifficulty defaultBotDifficulty = BotDifficulty.Medium;

    private bool[] isBot;
    private BotDifficulty[] botDifficulties; // ذخیره سطح سختی هر بات

    private void InitBots()
    {
        isBot = new bool[PLAYER_COUNT];
        botDifficulties = new BotDifficulty[PLAYER_COUNT];

        Debug.Log($"<color=yellow>[Bot Debug] Members.Count = {Members.Count}</color>");

        // ۱. خواندن تنظیمات میز از MatchmakingManager
        GameModeConfig currentMode = MatchmakingManager.CurrentMode;
        List<BotDifficulty> botPool = new List<BotDifficulty>();

        if (currentMode != null)
        {
            // پر کردن استخر بات‌ها بر اساس تنظیمات اینسبکتور
            for (int i = 0; i < currentMode.easyBotCount; i++) botPool.Add(BotDifficulty.Easy);
            for (int i = 0; i < currentMode.mediumBotCount; i++) botPool.Add(BotDifficulty.Medium);
            for (int i = 0; i < currentMode.hardBotCount; i++) botPool.Add(BotDifficulty.Hard);
        }

        // اگر طراح در اینسپکتور تعداد بات‌ها را کمتر از ۳ تنظیم کرده بود، بقیه را با پیش‌فرض پر کن
        while (botPool.Count < 3)
        {
            botPool.Add(defaultBotDifficulty);
        }

        // بُر زدن لیست بات‌ها (تا بازیکن نداند بات سخت در کدام صندلی می‌نشیند)
        ShuffleList(botPool);

        int botAssignIndex = 0;

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (i < Members.Count)
            {
                var member = Members[i];
                isBot[i] = member == null || member.Type == MemberType.Bot;
            }
            else
            {
                isBot[i] = true;
            }

            if (isBot[i])
            {
                // اختصاص دادن سطح سختی از استخری که ساختیم
                if (botAssignIndex < botPool.Count)
                {
                    botDifficulties[i] = botPool[botAssignIndex];
                    botAssignIndex++;
                }
                else
                {
                    botDifficulties[i] = defaultBotDifficulty; // محض اطمینان
                }

                Debug.Log($"<color=orange>[Bot] Slot {i} assigned as a {botDifficulties[i]} bot</color>");
            }
        }
    }

    // متد کمکی برای بُر زدن (Shuffle) لیست بات‌ها
    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            T temp = list[i];
            int randomIndex = UnityEngine.Random.Range(i, list.Count);
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }

    public bool IsBot(int playerIndex)
    {
        return isBot != null && playerIndex >= 0 && playerIndex < isBot.Length && isBot[playerIndex];
    }

    public void TryBotAction()
    {
        // 🟢 فوق حیاتی: در زمان سیمولیت تاریخچه (ریکانکت)، بات‌ها هیچ دیتایی به سرور نمی‌فرستند
        // تا با تاریخچه‌ی در حال لود تداخل پیدا نکند و سرور فریز نشود.
        if (IsCatchingUp) return;

        if (currentPhase == GamePhase.Playing && !IsBot(currentTurnIndex)) return;
        if (currentPhase == GamePhase.ChoosingTrump && !IsBot(hakemIndex)) return;

        if (currentPhase == GamePhase.ChoosingTrump)
        {
            IECall(IE_BotChooseTrump());
        }
        else if (currentPhase == GamePhase.Playing)
        {
            IECall(IE_BotPlayCard());
        }
    }

    // ─── منطق تعیین حکم ──────────────────────────────────────────────────────────

    private IEnumerator IE_BotChooseTrump()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        // 🟢 تغییر: اینجا هم باید از SmartWait استفاده کنی تا اگر وسط تعیین حکم ریکانکت شدی، گیر نکند
        yield return SmartWait(delay);

        if (currentPhase != GamePhase.ChoosingTrump) yield break;

        var hand = players[hakemIndex].Hand;
        BotDifficulty difficulty = botDifficulties[hakemIndex];
        int bestSuitIndex = 0;

        // ... بقیه کدهای سوییچ کیس (Switch Case) دقیقاً مثل قبل باقی می‌مونه ...
        switch (difficulty)
        {
            case BotDifficulty.Easy:
                bestSuitIndex = Random.Range(0, 4);
                break;

            case BotDifficulty.Medium:
                int[] countScores = new int[4];
                foreach (var card in hand) countScores[(int)card.Suit]++;
                bestSuitIndex = GetMaxIndex(countScores);
                break;

            case BotDifficulty.Hard:
                float[] weightedScores = new float[4];
                foreach (var card in hand)
                {
                    int suitIdx = (int)card.Suit;
                    weightedScores[suitIdx] += 1f;

                    int val = GetCardValue(card);
                    if (val == 14) weightedScores[suitIdx] += 2.0f;
                    if (val == 13) weightedScores[suitIdx] += 1.5f;
                    if (val == 12) weightedScores[suitIdx] += 1.0f;
                }
                bestSuitIndex = GetMaxIndex(weightedScores);
                break;
        }

        Debug.Log($"<color=orange>[Bot] Hakem bot {hakemIndex} ({difficulty}) chose trump: {(Suit)bestSuitIndex}</color>");
        NetCall("Net_ChooseTrump", bestSuitIndex);
    }

    // ─── منطق بازی کردن کارت ──────────────────────────────────────────────────────

    private IEnumerator IE_BotPlayCard()
    {
        float delay = Random.Range(botMinDelay, botMaxDelay);

        // 🟢 تغییر: بات هم در حالت Catch-up نباید مکث کند
        yield return SmartWait(delay);

        if (currentPhase != GamePhase.Playing) yield break;
        if (currentTurnIndex < 0 || currentTurnIndex >= PLAYER_COUNT) yield break;
        if (!IsBot(currentTurnIndex)) yield break;

        var playable = GetPlayableCardsForPlayer(currentTurnIndex);
        if (playable.Count == 0) yield break;

        BotDifficulty difficulty = botDifficulties[currentTurnIndex];
        Card cardToPlay = playable[0]; // Fallback

        switch (difficulty)
        {
            case BotDifficulty.Easy:
                // آسان: انتخاب کارت کاملا تصادفی از بین کارت‌های مجاز
                cardToPlay = playable[Random.Range(0, playable.Count)];
                break;

            case BotDifficulty.Medium:
                // متوسط: همیشه سعی می‌کند بالاترین کارت مجازش را بازی کند تا دست را بگیرد
                cardToPlay = playable.OrderByDescending(c => GetCardValue(c)).First();
                break;

            case BotDifficulty.Hard:
                cardToPlay = GetHardBotCard(playable, currentTurnIndex);
                break;
        }

        Debug.Log($"<color=orange>[Bot] Bot {currentTurnIndex} ({difficulty}) plays: {cardToPlay.ToEmojiString()}</color>");
        NetCall("Net_PlayCard", currentTurnIndex, cardToPlay.Id);
    }

    private Card GetHardBotCard(List<Card> playable, int botIndex)
    {
        // 1. اگر بات شروع کننده تریک است (PlayedCards خالی است)
        if (CurrentTrick.PlayedCards.Count == 0)
        {
            return playable.OrderByDescending(c => (int)c.Rank).First();
        }

        // 2. وضعیت فعلی دست را بررسی می‌کنیم
        int partnerIndex = (botIndex + 2) % 4;
        bool isPartnerWinning = CurrentTrick.GetCurrentWinningPlayerIndex() == partnerIndex;

        if (isPartnerWinning)
        {
            // هم‌تیمی در حال بردن است، پایین‌ترین کارت را می‌اندازیم
            return playable.OrderBy(c => (int)c.Rank).First();
        }
        else
        {
            // هم‌تیمی برنده نیست، باید سعی کنیم دست را بگیریم
            Card currentWinningCard = CurrentTrick.GetCurrentWinningCard();

            // پیدا کردن کارت‌هایی که می‌توانند کارت برنده فعلی را شکست دهند
            // (اینجا از متد Beats خودت در TrickManager ایده گرفتیم)
            var winningCards = playable.Where(c => CanBeatCard(c, currentWinningCard, TrumpSuit)).ToList();

            if (winningCards.Count > 0)
            {
                // پایین‌ترین کارتی که می‌تواند دست را بگیرد
                return winningCards.OrderBy(c => (int)c.Rank).First();
            }
            else
            {
                // هیچ کارتی برای بردن نداریم، کم‌ارزش‌ترین کارت را رد می‌دهیم
                return playable.OrderBy(c => (int)c.Rank).First();
            }
        }
    }

    // ─── Helper Methods ─────────────────────────────────────────────────────────

    private int GetMaxIndex(int[] array)
    {
        int maxIdx = 0;
        for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
        return maxIdx;
    }

    private int GetMaxIndex(float[] array)
    {
        int maxIdx = 0;
        for (int i = 1; i < array.Length; i++) if (array[i] > array[maxIdx]) maxIdx = i;
        return maxIdx;
    }

    // فرض: کارت‌ها دارای فیلد Rank هستند یا از Enum استفاده می‌کنند. 
    // این متد را بر اساس کلاس Card خودت تنظیم کن.
    private int GetCardValue(Card card)
    {
        return (int)card.Rank;
    }

    // این منطق بررسی می‌کند که آیا کارت A می‌تواند کارت B را ببرد؟
    private bool CanBeatCard(Card a, Card b, Suit trump)
    {
        if (a.Suit == b.Suit) return GetCardValue(a) > GetCardValue(b);
        if (a.Suit == trump) return true; // کارت ما حکم است و کارت برنده روی زمین حکم نیست (چون شرط بالا رد شده)
        return false;
    }
}
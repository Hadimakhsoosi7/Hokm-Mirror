using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra;
using Hokm;

public partial class HokmGameSession
{
    [Header("=== Bot Settings ===")]
    [SerializeField] private float botMinDelay = 1.0f;
    [SerializeField] private float botMaxDelay = 6.0f;
    [SerializeField] private BotDifficulty defaultBotDifficulty = BotDifficulty.Medium;

    private bool[] isBot;
    private BotDifficulty[] botDifficulties;
    private int currentBotActionToken = 0;

    private void InitBots()
    {
        isBot = new bool[PLAYER_COUNT];
        botDifficulties = new BotDifficulty[PLAYER_COUNT];

        GameModeConfig currentMode = MatchmakingManager.CurrentMode;
        List<BotDifficulty> botPool = new List<BotDifficulty>();

        if (currentMode != null)
        {
            for (int i = 0; i < currentMode.easyBotCount; i++) botPool.Add(BotDifficulty.Easy);
            for (int i = 0; i < currentMode.mediumBotCount; i++) botPool.Add(BotDifficulty.Medium);
            for (int i = 0; i < currentMode.hardBotCount; i++) botPool.Add(BotDifficulty.Hard);
        }

        while (botPool.Count < 3) botPool.Add(defaultBotDifficulty);

        ShuffleListDeterministic(botPool, GetBotAssignmentSeed());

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
                botDifficulties[i] = botAssignIndex < botPool.Count ? botPool[botAssignIndex++] : defaultBotDifficulty;
            }
        }
    }

    private int GetBotAssignmentSeed()
    {
        unchecked
        {
            int seed = 17;
            foreach (SessionMember member in Members
                         .Where(member => member != null)
                         .OrderBy(member => member.PlayerId))
            {
                seed = (seed * 31) + member.PlayerId;
                seed = (seed * 31) + (int)member.Type;
            }

            return seed;
        }
    }

    private void ShuffleListDeterministic<T>(List<T> list, int seed)
    {
        System.Random random = new System.Random(seed);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex = random.Next(i + 1);
            (list[i], list[randomIndex]) = (list[randomIndex], list[i]);
        }
    }

    public bool IsBot(int playerIndex)
    {
        return isBot != null && playerIndex >= 0 && playerIndex < isBot.Length && isBot[playerIndex];
    }

    private void EnableHardBotTakeover(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (isBot != null && playerIndex < isBot.Length)
        {
            if (!isBot[playerIndex] && !IsTutorial && !IsSessionPlayback && !IsCatchingUp)
                PlayerEngagementAnalytics.Takeover();
            isBot[playerIndex] = true;
        }

        if (botDifficulties != null && playerIndex < botDifficulties.Length)
        {
            botDifficulties[playerIndex] = BotDifficulty.Hard;
        }
    }

    private void DisableBotTakeover(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= PLAYER_COUNT) return;

        if (isBot != null && playerIndex < isBot.Length)
        {
            isBot[playerIndex] = false;
        }
    }

    public void TryBotAction()
    {
        currentBotActionToken++;
        int myToken = currentBotActionToken;

        if (IsCatchingUp) return;

        int botIndex;
        if (currentPhase == GamePhase.ChoosingTrump || currentPhase == GamePhase.ExchangingKitty)
            botIndex = hakemIndex;
        else if (currentPhase == GamePhase.Playing || currentPhase == GamePhase.Bidding ||
                 currentPhase == GamePhase.LiarsPlaying)
            botIndex = currentTurnIndex;
        else
            return;

        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) return;

        if (currentPhase == GamePhase.ChoosingTrump)
        {
            IECall(IE_BotChooseTrump(myToken, botIndex));
        }
        else if (currentPhase == GamePhase.Playing)
        {
            IECall(IE_BotPlayCard(myToken, botIndex));
        }
        else if (currentPhase == GamePhase.Bidding)
        {
            IECall(IE_BotPlaceBid(myToken, botIndex));
        }
        else if (currentPhase == GamePhase.ExchangingKitty)
        {
            IECall(IE_BotDiscardKitty(myToken, botIndex));
        }
        else if (currentPhase == GamePhase.LiarsPlaying)
        {
            IECall(IE_BotLiarsTurn(myToken, botIndex));
        }
    }

    private IEnumerator IE_BotChooseTrump(int actionToken, int botIndex)
    {
        float delay = UnityEngine.Random.Range(botMinDelay, botMaxDelay);

        // The search thinks during the delay; without it the bot decides after the delay, as before.
        SearchJob search = TryStartSearch(botIndex, SearchDecision.Trump, null, delay);

        yield return IEWait(delay);
        yield return IE_WaitForSearch(search);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.ChoosingTrump) yield break;
        if (hakemIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        int bestSuitIndex = TakeSearchTrump(search) ?? botPolicy.ChooseTrump(CreateBotContext(botIndex, null));

        NetCall("Net_ChooseTrump", bestSuitIndex);
    }

    private IEnumerator IE_BotPlayCard(int actionToken, int botIndex)
    {
        float delay = UnityEngine.Random.Range(botMinDelay, botMaxDelay);

        SearchJob search = null;
        if (currentPhase == GamePhase.Playing && currentTurnIndex == botIndex)
        {
            List<Card> playableNow = GetPlayableCardsForPlayer(botIndex);

            // A forced card needs no thinking.
            if (playableNow.Count > 1) search = TryStartSearch(botIndex, SearchDecision.Card, playableNow, delay);
        }

        yield return IEWait(delay);
        yield return IE_WaitForSearch(search);

        if (actionToken != currentBotActionToken) yield break;
        if (currentPhase != GamePhase.Playing) yield break;
        if (currentTurnIndex != botIndex) yield break;
        if (!IsBot(botIndex) || !AmIProxyForPlayer(botIndex)) yield break;

        var playable = GetPlayableCardsForPlayer(botIndex);
        if (playable.Count == 0) yield break;

        Card cardToPlay = TakeSearchCard(search, playable) ?? botPolicy.ChooseCard(CreateBotContext(botIndex, playable));
        cardToPlay = TutorialBotCard(botIndex, cardToPlay, playable);

        NetCall("Net_PlayCard", botIndex, cardToPlay.Id);
    }

    private BotContext CreateBotContext(int botIndex, List<Card> playable)
    {
        return new BotContext
        {
            Difficulty = botDifficulties[botIndex],
            BotIndex = botIndex,
            HakemIndex = hakemIndex,
            TrumpSuit = trumpSuit,
            Hand = players[botIndex].Hand,
            Playable = playable,
            Trick = currentTrick,
            PlayedCards = playedCardsThisRound,
            RandomRange = UnityEngine.Random.Range,

            // Read only by the search bot, which gets copies (CreateSearchContext).
            PlayHistory = playHistoryThisRound,
            OwnDiscards = botIndex == hakemIndex ? discardsThisRound : null,
            RoundTrump = roundTrumpSuit,
            TrickNumber = trickNumber,
            WinningBid = winningBid,
            Team0Tricks = team0Tricks,
            Team1Tricks = team1Tricks,
            Team0RoundPoints = team0RoundPoints,
            Team1RoundPoints = team1RoundPoints,
            Team0MatchScore = team0MatchScore,
            Team1MatchScore = team1MatchScore,
            WinsNeeded = HokmMatchConfig.I.WinsNeeded
        };
    }
}

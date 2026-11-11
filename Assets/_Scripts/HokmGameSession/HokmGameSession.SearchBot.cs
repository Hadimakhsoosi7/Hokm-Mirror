using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Hokm;
using UnityEngine;

/// <summary>
/// Runs SearchBotPolicy for Hard bots on a worker thread while the bot's normal delay passes.
/// Safety for weak phones:
/// - it is off unless the table's TablesData row sets botSearchWorlds above 0;
/// - the worker gets copies only, never live session objects;
/// - each decision has a time limit inside the bot delay, and fewer deals on weak devices;
/// - when the worker is late or fails, the old bot decides at once, as before.
/// </summary>
public partial class HokmGameSession
{
    [Header("=== Search Bots ===")]
    [Tooltip("Local kill switch. Search runs only when this is on and the table's TablesData row sets botSearchWorlds.")]
    [SerializeField] private bool allowSearchBots = true;

    private const int MaxSearchWorlds = 40;
    private const int MinSearchMilliseconds = 150;
    private const int MaxSearchMilliseconds = 1500;
    private const float SearchExtraWaitSeconds = 0.4f;
    private const float SearchCancelWaitSeconds = 0.3f;
    private const float SearchPollSeconds = 0.05f;

    private readonly List<TrickManager.PlayedCard> playHistoryThisRound = new List<TrickManager.PlayedCard>();
    private readonly List<Card> discardsThisRound = new List<Card>();
    private Suit roundTrumpSuit;
    private string activeModeName = string.Empty;
    private bool searchFailureLogged;

    private enum SearchDecision
    {
        Card,
        Trump,
        Bid,
        Discards
    }

    /// <summary>The worker's result. The main thread reads it only after Done is true.</summary>
    private sealed class SearchJob
    {
        public volatile SearchBotPolicy Policy;
        public volatile bool Done;
        public Card Card;
        public int Number;
        public List<Card> Cards;
    }

    private void ResetSearchRoundState()
    {
        playHistoryThisRound.Clear();
        discardsThisRound.Clear();
    }

    /// <summary>Deals per decision for this table, or 0 when search is off.</summary>
    private int GetSearchWorldCount(int botIndex)
    {
#if UNITY_WEBGL
        return 0;
#else
        if (!allowSearchBots) return 0;
        if (botDifficulties == null || botDifficulties[botIndex] != BotDifficulty.Hard) return 0;

        GameModeConfig mode = MatchmakingManager.CurrentMode;
        if (mode == null || mode.botSearchWorlds <= 0 || mode.modeName != activeModeName) return 0;

        int worlds = Mathf.Min(mode.botSearchWorlds, MaxSearchWorlds);

        // Weak devices get half the deals: a slightly weaker bot, but half the CPU and memory.
        if (SystemInfo.processorCount <= 4 || SystemInfo.systemMemorySize < 3000)
        {
            worlds = Mathf.Max(1, worlds / 2);
        }

        return worlds;
#endif
    }

    /// <summary>Starts a search for this bot, or returns null when search is off. Main thread only.</summary>
    private SearchJob TryStartSearch(int botIndex, SearchDecision decision, List<Card> playable, float thinkSeconds)
    {
        int worlds = GetSearchWorldCount(botIndex);
        if (worlds <= 0) return null;

        try
        {
            // Everything the worker reads is copied here, on the main thread.
            IGameRules rules = gameRules.Clone();
            BotContext context = CreateSearchContext(botIndex, playable, rules);
            AuctionSnapshot auction = currentAuction != null ? new AuctionSnapshot(currentAuction) : null;
            string modeName = activeModeName;
            int kittySize = gameRules.KittySize;

            var settings = new SearchSettings
            {
                WorldCount = worlds,
                MaxMilliseconds = Mathf.Clamp(Mathf.RoundToInt(thinkSeconds * 1000f) - 100, MinSearchMilliseconds, MaxSearchMilliseconds)
            };

            var job = new SearchJob();

            var thread = new Thread(() => RunSearch(job, decision, rules, modeName, settings, context, auction, kittySize))
            {
                IsBackground = true,
                Name = "HokmBotSearch"
            };

            try
            {
                thread.Priority = System.Threading.ThreadPriority.BelowNormal;
            }
            catch (Exception)
            {
                // Some platforms do not allow it; normal priority is fine.
            }

            thread.Start();
            return job;
        }
        catch (Exception exception)
        {
            LogSearchFailure(exception);
            return null;
        }
    }

    /// <summary>Worker thread. It must not touch Unity or the session.</summary>
    private static void RunSearch(
        SearchJob job,
        SearchDecision decision,
        IGameRules rules,
        string modeName,
        SearchSettings settings,
        BotContext context,
        AuctionSnapshot auction,
        int kittySize)
    {
        try
        {
            var generic = new GenericBotPolicy(rules, GameModes.CreateBotPolicy(modeName, rules));
            job.Policy = new SearchBotPolicy(rules, generic, settings);

            switch (decision)
            {
                case SearchDecision.Card:
                    job.Card = job.Policy.ChooseCard(context);
                    break;
                case SearchDecision.Trump:
                    job.Number = job.Policy.ChooseTrump(context);
                    break;
                case SearchDecision.Bid:
                    job.Number = job.Policy.ChooseBid(context, auction);
                    break;
                case SearchDecision.Discards:
                    job.Cards = job.Policy.ChooseDiscards(context, kittySize);
                    break;
            }
        }
        catch (Exception)
        {
            // No result: the main thread uses the old bot. Unity's log is not thread-safe, so nothing is logged here.
            job.Card = null;
            job.Cards = null;
            job.Number = int.MinValue;
        }
        finally
        {
            job.Done = true;
        }
    }

    /// <summary>Waits a little for a late search, then asks it to stop. The caller falls back when it is still not done.</summary>
    private IEnumerator IE_WaitForSearch(SearchJob job)
    {
        if (job == null) yield break;

        for (float waited = 0f; !job.Done && waited < SearchExtraWaitSeconds; waited += SearchPollSeconds)
        {
            yield return IEWait(SearchPollSeconds);
        }

        if (job.Done) yield break;

        job.Policy?.Cancel();

        for (float waited = 0f; !job.Done && waited < SearchCancelWaitSeconds; waited += SearchPollSeconds)
        {
            yield return IEWait(SearchPollSeconds);
        }
    }

    private Card TakeSearchCard(SearchJob job, List<Card> playable)
    {
        if (job == null || !job.Done || job.Card == null) return null;
        return playable.Contains(job.Card) ? job.Card : null;
    }

    private int? TakeSearchTrump(SearchJob job)
    {
        if (job == null || !job.Done) return null;
        return job.Number >= (int)Suit.Clubs && job.Number <= (int)Suit.Spades ? job.Number : (int?)null;
    }

    private int? TakeSearchBid(SearchJob job)
    {
        if (job == null || !job.Done || currentAuction == null) return null;
        return currentAuction.IsLegalBid(job.Number) ? job.Number : (int?)null;
    }

    private string TakeSearchDiscards(SearchJob job, int playerIndex)
    {
        if (job == null || !job.Done || job.Cards == null) return null;

        string cardIds = FormatCardIds(job.Cards);
        return TryParseDiscards(cardIds, players[playerIndex], out _) ? cardIds : null;
    }

    /// <summary>A context with copies of every list, so the worker never reads live state.</summary>
    private BotContext CreateSearchContext(int botIndex, List<Card> playable, IGameRules rulesCopy)
    {
        BotContext live = CreateBotContext(botIndex, playable);

        TrickManager trick = null;
        if (currentPhase == GamePhase.Playing && currentTrick != null)
        {
            trick = new TrickManager(rulesCopy, currentTrick.TrumpSuit);
            foreach (TrickManager.PlayedCard played in currentTrick.PlayedCards)
            {
                trick.AddCard(played.PlayerIndex, played.Card);
            }
        }

        var random = new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));

        live.Hand = new List<Card>(live.Hand);
        live.Playable = playable != null ? new List<Card>(playable) : null;
        live.Trick = trick;
        live.PlayedCards = new List<Card>(playedCardsThisRound);
        live.PlayHistory = new List<TrickManager.PlayedCard>(playHistoryThisRound);
        live.OwnDiscards = live.OwnDiscards != null ? new List<Card>(live.OwnDiscards) : null;
        live.RandomRange = random.Next;

        return live;
    }

    private void LogSearchFailure(Exception exception)
    {
        if (searchFailureLogged) return;
        searchFailureLogged = true;

        GameLog.LogWarning("[SearchBot] Search could not start; the old bot decides instead.");
        Debug.LogException(exception);
    }

    /// <summary>The auction values a bid decision reads, frozen for the worker.</summary>
    private sealed class AuctionSnapshot : IAuction
    {
        public AuctionSnapshot(IAuction source)
        {
            CurrentBidder = source.CurrentBidder;
            FirstBid = source.FirstBid;
            BidStep = source.BidStep;
            MinimumBid = source.MinimumBid;
            MaximumBid = source.MaximumBid;
            CanPass = source.CanPass;
            IsComplete = source.IsComplete;
            WinnerIndex = source.WinnerIndex;
            WinningBid = source.WinningBid;
        }

        public int CurrentBidder { get; }
        public int FirstBid { get; }
        public int BidStep { get; }
        public int MinimumBid { get; }
        public int MaximumBid { get; }
        public bool CanPass { get; }
        public bool IsComplete { get; }
        public int WinnerIndex { get; }
        public int WinningBid { get; }

        public bool IsLegalBid(int bid)
        {
            if (IsComplete) return false;
            if (bid == Auction.PassBid) return CanPass;
            return bid >= MinimumBid && bid <= MaximumBid && (bid - FirstBid) % BidStep == 0;
        }

        public bool TryApply(int playerIndex, int bid) => false;
    }
}

using System.Collections.Generic;
using System.Reflection;
using Hokm;
using Tetra;
using Tetra.Data;
using UnityEngine;

/// <summary>
/// Offline mode tutorial. When ModeTutorialLaunch has a pending mode, the session runs as a local
/// Tetra sandbox (no server, no packets sent), deals the scripted hands and lets
/// ModeTutorialDirector force the lesson moves. Online play never reaches any of this.
/// </summary>
public partial class HokmGameSession
{
    private ModeTutorialDirector tutorial;
    private TutorialScript tutorialScript;
    private readonly Queue<KeyValuePair<string, object[]>> tutorialCalls = new Queue<KeyValuePair<string, object[]>>();

    public bool IsTutorial => tutorial != null;

    public override void Start()
    {
        if (!ModeTutorialLaunch.IsPending)
        {
            base.Start();
            return;
        }

        StartTutorialSandbox(ModeTutorialLaunch.PendingMode);
    }

    private void StartTutorialSandbox(string modeName)
    {
        tutorialScript = TutorialScripts.Get(modeName);
        if (tutorialScript == null)
        {
            Debug.LogError($"[ModeTutorial] No script for mode '{modeName}'.");
            ModeTutorialLaunch.ExitToMenu();
            return;
        }

        tutorial = gameObject.AddComponent<ModeTutorialDirector>();
        tutorial.Begin(this, tutorialScript);

        botMinDelay = 0.7f;
        botMaxDelay = 1.3f;

        ResetSandboxClock();

        // Held still until the director has shown the introduction.
        TimeScale = 0f;

        var setup = new CustomInitSetup
        {
            seed = 12345,
            Speed = 1f,
            Mode = TetraServer.NetworkMode.TurnBase_deterministic,
        };

        string[] names = { GetOwnNickname(), "حریف", "یار تو", "حریف" };
        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            var member = new CustomInitSetup.Member
            {
                Nickname = names[i],
                isOwner = i == 0,
                Type = i == 0 ? MemberType.Player : MemberType.Bot,
                InputFlexData = i == 0 ? "{\"ModeName\":\"" + modeName + "\"}" : string.Empty,
            };

            setup.Teams.Add(new CustomInitSetup.Team { Members = new List<CustomInitSetup.Member> { member } });
        }

        InitSandBox(setup);
        GameLog.Log($"<color=cyan>[ModeTutorial] Offline sandbox started for {modeName}.</color>");
    }

    private static string GetOwnNickname()
    {
        try
        {
            string nickname = TetraServer.Nickname;
            return string.IsNullOrEmpty(nickname) ? "تو" : nickname;
        }
        catch
        {
            return "تو";
        }
    }

    // ---------- Local calls instead of network packets ----------

    // Hides NetworkGameSessionObject.NetCall for every call made inside this class.
    // Online it forwards unchanged; in the tutorial the call runs locally on the next frame.
    private new void NetCall(string methodName, params object[] param)
    {
        if (!IsTutorial)
        {
            base.NetCall(methodName, param);
            return;
        }

        tutorialCalls.Enqueue(new KeyValuePair<string, object[]>(methodName, param));
    }

    public void FlushTutorialCalls()
    {
        int guard = 32;
        while (tutorialCalls.Count > 0 && guard-- > 0)
        {
            KeyValuePair<string, object[]> call = tutorialCalls.Dequeue();
            MethodInfo method = GetType().GetMethod(
                call.Key,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (method == null)
            {
                Debug.LogError($"[ModeTutorial] Local call target '{call.Key}' was not found.");
                continue;
            }

            method.Invoke(this, call.Value);
        }
    }

    // ---------- Round setup ----------

    private void TutorialOnSessionStart()
    {
        if (!IsTutorial) return;

        hakemIndex = tutorialScript.startIndex;

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (IsBot(i)) botDifficulties[i] = BotDifficulty.Easy;
        }

        for (int i = 0; i < Members.Count && i < PLAYER_COUNT; i++)
        {
            Members[i].Avatar = i == 0 && TetraServer.Avatar != null ? TetraServer.Avatar : BotAvatar(i);
        }
    }

    private static FlexData BotAvatar(int index)
    {
        var avatar = new FlexData();
        avatar["Appearance"]["Selected"].asString = "Avatar0" + (index + 1);
        return avatar;
    }

    /// <summary>Replaces the shuffled deck with the scripted hands and sets the mode's round state.</summary>
    private void TutorialPrepareRound()
    {
        if (!IsTutorial) return;

        var steps = new List<KeyValuePair<int, int>>();
        if (gameRules.CreateAuction(hakemIndex, PLAYER_COUNT) == null && gameRules.InitialDealCount > 0)
        {
            steps.Add(new KeyValuePair<int, int>(hakemIndex, gameRules.InitialDealCount));
        }

        foreach (DealStep step in gameRules.RemainingDealSteps)
        {
            steps.Add(new KeyValuePair<int, int>((hakemIndex + step.SeatOffsetFromHakem) % PLAYER_COUNT, step.CardCount));
        }

        var queues = new Queue<Card>[PLAYER_COUNT];
        for (int i = 0; i < PLAYER_COUNT; i++) queues[i] = new Queue<Card>(tutorialScript.hands[i]);

        var order = new List<Card>();
        foreach (KeyValuePair<int, int> step in steps)
        {
            for (int c = 0; c < step.Value; c++)
            {
                if (queues[step.Key].Count == 0)
                {
                    Debug.LogError($"[ModeTutorial] {tutorialScript.modeName}: player {step.Key} has too few scripted cards.");
                    return;
                }

                order.Add(queues[step.Key].Dequeue());
            }
        }

        for (int i = 0; i < PLAYER_COUNT; i++)
        {
            if (queues[i].Count > 0)
                Debug.LogError($"[ModeTutorial] {tutorialScript.modeName}: player {i} has {queues[i].Count} cards too many.");
        }

        order.AddRange(tutorialScript.kitty);
        deck = Deck.FromOrder(order);

        if (gameRules is TreasureRules treasure && tutorialScript.bomb != null)
        {
            treasure.OverrideRoundState(tutorialScript.stars, tutorialScript.bomb, tutorialScript.goldenTrick);
        }

        if (gameRules is UpsideRules upside)
        {
            upside.PreferredFlameCards.Clear();
            foreach (Card card in tutorialScript.flameCards) upside.PreferredFlameCards.Add(card.Id);
        }
    }

    /// <summary>Ends the tutorial after its single round instead of scoring the match.</summary>
    private bool TutorialHandlesRoundEnd(int winningTeam)
    {
        if (!IsTutorial) return false;

        StopGameplayTimer();
        int hakemTeam = players[hakemIndex].TeamIndex;
        RoundScore score = gameRules.ScoreRound(new RoundContext(
            winningTeam,
            team0Tricks,
            team1Tricks,
            hakemTeam,
            winningBid,
            GetFinalRoundPoints(0, hakemTeam),
            GetFinalRoundPoints(1, hakemTeam)));

        SetPhase(GamePhase.RoundOver);
        tutorial.OnRoundEnded(score.WinningTeam == players[MyPlayerIndex].TeamIndex);
        return true;
    }

    // ---------- Forced moves ----------

    private bool TutorialSkipsTimer(int expectedPlayerIndex) => IsTutorial && expectedPlayerIndex == MyPlayerIndex;

    private List<Card> TutorialFilterPlayable(int playerIndex, List<Card> playable)
    {
        if (!IsTutorial || playerIndex != MyPlayerIndex) return playable;
        return tutorial.FilterPlayerCards(playable);
    }

    private bool TutorialAllowsCard(Card card) => !IsTutorial || tutorial.AllowsPlayerCard(card);
    private bool TutorialAllowsTrump(int suitIndex) => !IsTutorial || tutorial.AllowsTrump(suitIndex);
    private bool TutorialAllowsBid(int bid) => !IsTutorial || tutorial.AllowsBid(bid);
    private bool TutorialAllowsDiscard(List<Card> cards) => !IsTutorial || tutorial.AllowsDiscard(cards);

    private Card TutorialBotCard(int botIndex, Card chosen, List<Card> playable)
    {
        if (!IsTutorial) return chosen;
        Card scripted = tutorial.ScriptedCard(botIndex);
        if (scripted == null) return chosen;

        if (!playable.Contains(scripted))
        {
            Debug.LogError($"[ModeTutorial] Scripted card {scripted.ToShortString()} is not playable for player {botIndex}.");
            return chosen;
        }

        return scripted;
    }

    private int TutorialBotBid(int botIndex, int bid)
    {
        if (!IsTutorial) return bid;
        int? scripted = tutorial.ScriptedBid(botIndex);
        return scripted ?? bid;
    }
}

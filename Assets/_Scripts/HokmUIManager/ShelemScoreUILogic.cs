using Hokm;

/// <summary>Shelem round points and the winning bid, shown once the auction has ended.</summary>
public class ShelemScoreUILogic
{
    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;

    public ShelemScoreUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ui.shelemScorePanel != null) ui.shelemScorePanel.SetActive(false);

        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnTrickWon += HandleTrickWon;
        session.OnCatchupCompletedEvent += Refresh;
    }

    public void Dispose()
    {
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnTrickWon -= HandleTrickWon;
        session.OnCatchupCompletedEvent -= Refresh;
    }

    private void HandlePhaseChanged(GamePhase phase) => Refresh();

    private void HandleTrickWon(int winnerIndex, int team0Tricks, int team1Tricks) => Refresh();

    private void Refresh()
    {
        if (ui.shelemScorePanel == null) return;

        bool isVisible = session.CurrentAuction is ShelemAuction &&
                         session.WinningBid > 0 &&
                         session.CurrentPhase != GamePhase.MatchOver;

        ui.shelemScorePanel.SetActive(isVisible);
        if (!isVisible || ui.shelemScoreText == null) return;

        bool isMyTeamZero = session.MyPlayerIndex % 2 == 0;
        int myPoints = isMyTeamZero ? session.Team0RoundPoints : session.Team1RoundPoints;
        int opponentPoints = isMyTeamZero ? session.Team1RoundPoints : session.Team0RoundPoints;

        ui.shelemScoreText.text = $"ما: {myPoints}   حریف: {opponentPoints}   خواندن: {session.WinningBid}";
    }
}

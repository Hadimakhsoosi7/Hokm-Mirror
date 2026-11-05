using Hokm;

/// <summary>Thunder panel: the round points and the target of the round.</summary>
public class ThunderUILogic
{
    private readonly HokmUIManager ui;
    private readonly HokmGameSession session;

    public ThunderUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ui.thunderPanel != null) ui.thunderPanel.SetActive(false);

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
        if (ui.thunderPanel == null) return;

        var rules = session.Rules as ThunderRules;
        bool isVisible = rules != null &&
                         session.CurrentPhase != GamePhase.WaitingForPlayers &&
                         session.CurrentPhase != GamePhase.MatchOver;

        ui.thunderPanel.SetActive(isVisible);
        if (!isVisible || ui.thunderText == null) return;

        bool isMyTeamZero = session.MyPlayerIndex % 2 == 0;
        int myPoints = isMyTeamZero ? session.Team0RoundPoints : session.Team1RoundPoints;
        int opponentPoints = isMyTeamZero ? session.Team1RoundPoints : session.Team0RoundPoints;

        ui.thunderText.text = $"ما: {myPoints}   حریف: {opponentPoints}   هدف: {rules.RoundTarget}";
    }
}

using UnityEngine;
using TMPro;
using System.Collections;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    [Header("Current Round (Tricks)")]
    public int teamAScore;
    public int teamBScore;

    [Header("Overall Game Score")]
    public int teamAGames;
    public int teamBGames;
    public int gamesToWin = 7;

    [Header("UI References")]
    public TextMeshProUGUI roundScoreText;
    public TextMeshProUGUI gameScoreText;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void AddTrickPoint(int winnerIndex)
    {
        if (winnerIndex == 0 || winnerIndex == 2)
            teamAScore++;
        else
            teamBScore++;

        UpdateUI();
        CheckRoundWinner();
    }

    private void CheckRoundWinner()
    {
        if (teamAScore >= 7)
        {
            EndRound(true);
        }
        else if (teamBScore >= 7)
        {
            EndRound(false);
        }
    }

    private void EndRound(bool teamAWon)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.isRoundActive = false;
            GameManager.Instance.StopAllCoroutines();
        }

        int currentHakam = HokmGameManager.Instance.hakamIndex;
        bool hakamTeamWon = (teamAWon && (currentHakam == 0 || currentHakam == 2)) ||
                           (!teamAWon && (currentHakam == 1 || currentHakam == 3));

        if (teamAWon) teamAGames++;
        else teamBGames++;

        if (!hakamTeamWon)
        {
            HokmGameManager.Instance.hakamIndex = (currentHakam + 1) % 4;
        }

        teamAScore = 0;
        teamBScore = 0;
        UpdateUI();

        if (teamAGames >= gamesToWin || teamBGames >= gamesToWin)
        {
            Debug.Log("GAME OVER!");
        }
        else
        {
            StartCoroutine(PrepareNextRound());
        }
    }

    private IEnumerator PrepareNextRound()
    {
        yield return new WaitForSeconds(2.0f);

        foreach (var hand in TableManager.Instance.allPlayerHands)
        {
            hand.ClearHand();
        }

        TableManager.Instance.StartHokmDealing(
            HokmGameManager.Instance.hakamIndex,
            HokmGameManager.Instance.trumpSelectorUI
        );
    }

    public void UpdateUI()
    {
        if (roundScoreText) roundScoreText.text = $"{teamAScore} - {teamBScore}";
        if (gameScoreText) gameScoreText.text = $"{teamAGames} - {teamBGames}";
    }
}
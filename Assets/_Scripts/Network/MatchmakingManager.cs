using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Tetra.Data;
using System.Collections;
using TMPro;
using Hokm;

public class MatchmakingManager : MonoBehaviour
{
    [Header("Available Game Modes")]
    [SerializeField] private GameModeConfig[] gameModes;

    [Header("Matchmaking UI Panel")]
    public GameObject matchmakingPanel;
    public Image[] playerSlots;
    public Sprite questionMarkSprite;
    public Sprite checkmarkSprite;

    [Header("Timer Display")]
    [SerializeField] private TMP_Text timerText;

    private TetraServer.Lobby currentLobby;
    private bool isMatching = false;
    private float matchTimer = 0f;
    private bool timerStarted = false;
    private GameModeConfig selectedMode;

    void Start()
    {
        if (matchmakingPanel != null)
            matchmakingPanel.SetActive(false);
    }

    void Update()
    {
        if (!timerStarted) return;

        matchTimer += Time.deltaTime;

        if (timerText != null)
            timerText.text = Mathf.FloorToInt(matchTimer).ToString();
    }

    public void StartMatchmaking(int gameModeIndex)
    {
        if (gameModes == null || gameModeIndex >= gameModes.Length)
        {
            Debug.LogError("[Matchmaking] Invalid game mode index!");
            return;
        }

        selectedMode = gameModes[gameModeIndex];

        if (!TetraServer.IsConnected)
        {
            Debug.LogError("[Matchmaking] Not connected!");
            return;
        }

        if (isMatching) return;

        bool hasEnough = selectedMode.entryType == CurrencyType.Coin
            ? CurrencyManager.HasEnoughCoin(selectedMode.entryCost)
            : CurrencyManager.HasEnoughCash(selectedMode.entryCost);

        if (!hasEnough)
        {
            Debug.LogWarning($"[Matchmaking] Not enough {selectedMode.entryType}!");
            return;
        }

        if (selectedMode.entryType == CurrencyType.Coin)
        {
            CurrencyManager.SpendCoinAsync(selectedMode.entryCost, StartActualMatch);
        }
        else
        {
            CurrencyManager.SpendCashAsync(selectedMode.entryCost, StartActualMatch);
        }
    }

    private void StartActualMatch()
    {
        isMatching = true;
        matchmakingPanel.SetActive(true);
        UpdateUI(0);

        matchTimer = 0f;
        timerStarted = true;

        HokmMatchConfig.I.HandsPerRound = selectedMode.handsPerRound;

        FlexData inputFlexData = new FlexData();

        TetraServer.Match.Make("main", inputFlexData,
            (matchResult) =>
            {
                if (matchResult.Status == Status.Success)
                {
                    timerStarted = false;
                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    Debug.LogError("[Matchmaking] Failed!");
                    ResetMatchmaking();
                }
            },
            (lobby) =>
            {
                HandleActiveLobby(lobby);
            });
    }

    private void HandleActiveLobby(TetraServer.Lobby lobby)
    {
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
        }

        currentLobby = lobby;
        currentLobby.OnEnterMember += OnPlayerJoined;
        currentLobby.OnExitMember += OnPlayerLeft;

        UpdateUI(currentLobby.Members.Count);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member)
    {
        UpdateUI(currentLobby.Members.Count);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        UpdateUI(currentLobby.Members.Count);
    }

    private void UpdateUI(int playerCount)
    {
        for (int i = 0; i < 4; i++)
        {
            if (playerSlots != null && i < playerSlots.Length)
                playerSlots[i].sprite = i < playerCount ? checkmarkSprite : questionMarkSprite;
        }
    }

    private IEnumerator WaitForGameSession()
    {
        yield return new WaitUntil(() => TetraServer.HasGameSession);

        CleanupLobby();
        isMatching = false;
        SceneManager.LoadScene("GameScene");
    }

    public void CancelMatchmaking()
    {
        ResetMatchmaking();
    }

    private void ResetMatchmaking()
    {
        isMatching = false;
        timerStarted = false;
        matchTimer = 0f;

        if (matchmakingPanel != null)
            matchmakingPanel.SetActive(false);

        CleanupLobby();
    }

    private void CleanupLobby()
    {
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
        }
    }

    private void OnDestroy()
    {
        CleanupLobby();
    }
}

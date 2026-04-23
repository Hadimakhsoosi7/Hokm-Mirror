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

    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Matchmaker";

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
    if (gameModes == null || gameModeIndex >= gameModes.Length) return;
    if (!TetraServer.IsConnected || isMatching) return;

    selectedMode = gameModes[gameModeIndex];

    Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_GROUP, ENTITY_NAME);
    if (entity == null) return;

    // Use selectedMode.modeName instead of gameModeKey
    entity.RPC("JoinMatchmaking", (RPCCallBack cb) =>
    {
        if (cb.Success && cb.Value == "Success")
        {
            StartActualMatch();
        }
        else
        {
            Debug.LogError($"[Matchmaking] Join failed: {cb.Value}");
        }
    }, selectedMode.modeName); 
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
    inputFlexData["Mode"] = selectedMode.modeName; // Updated here as well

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
                CancelMatchmaking();
            }
        },
        (lobby) =>
        {
            HandleActiveLobby(lobby);
        });
}

    public void CancelMatchmaking()
    {
        if (!isMatching) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_GROUP, ENTITY_NAME);
        if (entity != null)
        {
            entity.RPC("CancelMatchmaking", (RPCCallBack cb) =>
            {
                ResetMatchmaking();
            });
        }
        else
        {
            ResetMatchmaking();
        }
    }

    private void HandleActiveLobby(TetraServer.Lobby lobby)
    {
        CleanupLobby();
        currentLobby = lobby;
        currentLobby.OnEnterMember += OnPlayerJoined;
        currentLobby.OnExitMember += OnPlayerLeft;
        UpdateUI(currentLobby.Members.Count);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member) => UpdateUI(currentLobby.Members.Count);
    private void OnPlayerLeft(TetraServer.Lobby.Member member) => UpdateUI(currentLobby.Members.Count);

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

    private void ResetMatchmaking()
    {
        isMatching = false;
        timerStarted = false;
        matchTimer = 0f;
        if (matchmakingPanel != null) matchmakingPanel.SetActive(false);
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

    private void OnDestroy() => CleanupLobby();
}
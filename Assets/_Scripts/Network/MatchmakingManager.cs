using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Tetra.Data;
using System.Collections;
using TMPro;

public class MatchmakingManager : MonoBehaviour
{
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

    public void StartMatchmaking()
    {
        if (!TetraServer.IsConnected)
        {
            Debug.LogError("[Matchmaking] TetraServer is NOT connected!");
            return;
        }

        if (isMatching) return;

        isMatching = true;
        matchmakingPanel.SetActive(true);
        UpdateUI(0);

        matchTimer = 0f;
        timerStarted = true;

        Debug.Log("<color=cyan>[Matchmaking] Sending Match.Make request...</color>");

        FlexData inputFlexData = new FlexData();

        TetraServer.Match.Make("main", inputFlexData,
            (matchResult) =>
            {
                Debug.Log($"[Matchmaking] Callback! Status: {matchResult.Status}");

                if (matchResult.Status == Status.Success)
                {
                    Debug.Log("<color=green>[Matchmaking] Match Success!</color>");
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

        Debug.Log($"[Matchmaking] Lobby active — Players: {currentLobby.Members.Count}");
        UpdateUI(currentLobby.Members.Count);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member)
    {
        int count = currentLobby.Members.Count;
        Debug.Log($"[Matchmaking] Player joined! Total: {count}");
        UpdateUI(count);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        int count = currentLobby.Members.Count;
        Debug.Log($"[Matchmaking] Player left! Total: {count}");
        UpdateUI(count);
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
        Debug.Log("[Matchmaking] Waiting for GameSession...");

        yield return new WaitUntil(() => TetraServer.HasGameSession);

        Debug.Log("<color=green>[Matchmaking] GameSession ready! Loading GameScene...</color>");

        CleanupLobby();
        isMatching = false;
        SceneManager.LoadScene("GameScene");
    }

    public void CancelMatchmaking()
    {
        Debug.Log("[Matchmaking] Cancelled by user.");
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

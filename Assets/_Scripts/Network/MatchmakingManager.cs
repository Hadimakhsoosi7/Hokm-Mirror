using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Tetra.Data;
using System.Collections;

public class MatchmakingManager : MonoBehaviour
{
    [Header("Matchmaking UI Panel")]
    public GameObject matchmakingPanel;
    public Image[] playerSlots;
    public Sprite questionMarkSprite;
    public Sprite checkmarkSprite;

    private TetraServer.Lobby currentLobby;
    private bool isMatching = false;

    void Start()
    {
        if (matchmakingPanel != null)
            matchmakingPanel.SetActive(false);
    }

    public void StartMatchmaking()
    {
        Debug.Log("<color=yellow>StartMatchmaking() was called by the button!</color>");

        if (!TetraServer.IsConnected)
        {
            Debug.LogError("Error: TetraServer is NOT connected yet!");
            return;
        }

        if (isMatching)
        {
            Debug.LogWarning("Warning: isMatching is already true. Blocked double-click.");
            return;
        }

        isMatching = true;
        matchmakingPanel.SetActive(true);
        UpdateUI(0);

        Debug.Log("<color=cyan>Sending Match.Make request to server...</color>");

        FlexData inputFlexData = new FlexData();

        TetraServer.Match.Make("main", inputFlexData,
            (matchResult) => {
                Debug.Log($"Match callback received! Status: {matchResult.Status}");

                if (matchResult.Status == Status.Success)
                {
                    Debug.Log("Match Success! Waiting for Server Session...");
                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    Debug.LogError("Matchmaking Failed!");
                    isMatching = false;
                    matchmakingPanel.SetActive(false);
                }
            },
            (lobby) => {
                Debug.Log($"Lobby callback received! Players inside: {lobby.Members.Count}");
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
        Debug.Log($"Player joined! Total: {currentLobby.Members.Count}");
        UpdateUI(currentLobby.Members.Count);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        Debug.Log($"Player left! Total: {currentLobby.Members.Count}");
        UpdateUI(currentLobby.Members.Count);
    }

    private void UpdateUI(int playerCount)
    {
        int displayCount = Mathf.Min(playerCount, 4);

        for (int i = 0; i < 4; i++)
        {
            if (playerSlots != null && i < playerSlots.Length)
            {
                if (i < displayCount)
                    playerSlots[i].sprite = checkmarkSprite;
                else
                    playerSlots[i].sprite = questionMarkSprite;
            }
        }
    }

    private IEnumerator WaitForGameSession()
    {
        yield return new WaitUntil(() => TetraServer.HasGameSession);

        Debug.Log("<color=green>Server created GameSession! Going to GameScene...</color>");

        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
        }

        isMatching = false;
        SceneManager.LoadScene("GameScene");
    }

    private void OnDestroy()
    {
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
        }
    }
}
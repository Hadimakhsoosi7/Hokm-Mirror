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

    // تعداد بازیکن واقعی — بقیه بات هستن
    public static int RealPlayerCount { get; private set; } = 0;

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
            timerText.text = Mathf.CeilToInt(matchTimer).ToString();
    }

    public void StartMatchmaking()
    {
        if (!TetraServer.IsConnected)
        {
            Debug.LogError("TetraServer is NOT connected!");
            return;
        }

        if (isMatching) return;

        isMatching = true;
        matchmakingPanel.SetActive(true);
        UpdateUI(0);

        matchTimer = 0f;
        timerStarted = true;

        FlexData inputFlexData = new FlexData();

        TetraServer.Match.Make("main", inputFlexData,
            (matchResult) =>
            {
                if (matchResult.Status == Status.Success)
                {
                    Debug.Log("Match Success!");
                    timerStarted = false;

                    RealPlayerCount = currentLobby != null ? currentLobby.Members.Count : 1;

                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    Debug.LogError("Matchmaking Failed!");
                    isMatching = false;
                    timerStarted = false;
                    matchmakingPanel.SetActive(false);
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

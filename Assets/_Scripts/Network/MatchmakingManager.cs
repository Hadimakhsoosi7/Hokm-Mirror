using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Tetra;
using Tetra.Data;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Hokm;
using Newtonsoft.Json.Linq;
using System;

public class MatchmakingManager : MonoBehaviour
{
    public static GameModeConfig CurrentMode { get; private set; }

    [Header("Available Game Modes")]
    [SerializeField] private GameModeConfig[] gameModes;

    [Header("Matchmaking UI Panel")]
    public GameObject matchmakingPanel;

    [Header("Timer Display")]
    [SerializeField] private TMP_Text timerText;

    [Header("Player Info in Slots")]
    [SerializeField] private Image[] playerAvatarImages;
    [SerializeField] private TMP_Text[] playerNameTexts;
    [SerializeField] private AvatarDatabase avatarDatabase;
    [SerializeField] private Sprite defaultAvatarSprite;

    [Header("Cancel Button")]
    [SerializeField] private Button cancelButton;

    private TetraServer.Lobby currentLobby;
    private bool isMatching = false;
    private float matchTimer = 0f;
    private bool timerStarted = false;
    private GameModeConfig selectedMode;

    void Start()
    {
        if (matchmakingPanel != null)
            matchmakingPanel.SetActive(false);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(CancelMatchmaking);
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

        if (selectedMode.entryType == CurrencyType.Coin)
        {
            if (CurrencyManager.HasEnoughCoin(selectedMode.entryCost))
            {
                StartActualMatch();
            }
            else
            {
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(
                    selectedMode.entryCost,
                    (requiredCash) =>
                    {
                        Debug.Log($"[Matchmaking] User confirmed to pay {requiredCash} cash. Requesting exchange...");

                        CurrencyManager.ExchangeCashForCoin(
                            requiredCash,
                            () =>
                            {
                                Debug.Log("[Matchmaking] Exchange successful. Starting match...");
                                StartActualMatch();
                            },
                            (errorMsg) =>
                            {
                                Debug.LogError($"[Matchmaking] Exchange failed: {errorMsg}");
                            }
                        );
                    },
                    () =>
                    {
                        Debug.Log("[Matchmaking] Opening store tab...");
                        if (FooterMenu.Instance != null)
                        {
                            FooterMenu.Instance.OnShopClicked();
                        }
                    }
                );
            }
        }
        else if (selectedMode.entryType == CurrencyType.Cash)
        {
            if (CurrencyManager.HasEnoughCash(selectedMode.entryCost))
            {
                StartActualMatch();
            }
            else
            {
                NotEnoughCurrencyManager.Instance.HandleCashShortage(
                    selectedMode.entryCost,
                    () =>
                    {
                        Debug.Log("[Matchmaking] Opening store tab...");
                        if (FooterMenu.Instance != null)
                        {
                            FooterMenu.Instance.OnShopClicked();
                        }
                    }
                );
            }
        }
    }

    private void StartActualMatch()
    {
        isMatching = true;
        matchmakingPanel.SetActive(true);
        UpdateUISlots(0);

        matchTimer = 0f;
        timerStarted = true;

        CurrentMode = selectedMode;

        HokmMatchConfig.I.WinsNeeded = selectedMode.handsPerRound;

        FlexData inputFlexData = new FlexData();
        inputFlexData["ModeName"].asString = selectedMode.modeName;

        // ----------------------------------------------------
        // تغییر جدید: مشخص کردن کلید مچ‌میکینگ بر اساس اسم میز
        string matchKey = "main"; // پیش‌فرض برای Table_1 و Table_2

        if (selectedMode.modeName == "Table_3")
        {
            matchKey = "match_table_3";
        }
        else if (selectedMode.modeName == "Table_4")
        {
            matchKey = "match_table_4";
        }
        // ----------------------------------------------------

        // ارسال کلید داینامیک به سرور
        TetraServer.Match.Make(matchKey, inputFlexData,
            (matchResult) =>
            {
                if (matchResult.Status == Status.Success)
                {
                    timerStarted = false;
                    StartCoroutine(WaitForGameSession());
                }
                else
                {
                    Debug.LogError($"[Matchmaking] Failed! Status: {matchResult.Status}");
                    ResetMatchmaking();
                }
                CurrencyManager.Refresh();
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

        UpdateUISlots(currentLobby.Members.Count);
    }

    private void OnPlayerJoined(TetraServer.Lobby.Member member)
    {
        UpdateUISlots(currentLobby.Members.Count);
    }

    private void OnPlayerLeft(TetraServer.Lobby.Member member)
    {
        UpdateUISlots(currentLobby.Members.Count);
    }

    private void UpdateUISlots(int playerCount)
    {
        List<TetraServer.Lobby.Member> members = currentLobby?.Members;

        for (int i = 0; i < 4; i++)
        {
            bool slotFilled = i < playerCount;

            if (slotFilled && members != null && i < members.Count)
            {
                var member = members[i];
                var info = member.AccountInfo;

                if (playerNameTexts != null && i < playerNameTexts.Length && playerNameTexts[i] != null)
                {
                    playerNameTexts[i].text = info?.Nickname ?? "???";
                    playerNameTexts[i].gameObject.SetActive(true);
                }

                if (playerAvatarImages != null && i < playerAvatarImages.Length && playerAvatarImages[i] != null)
                {
                    playerAvatarImages[i].sprite = GetAvatarSprite(info?.Avatar);
                    playerAvatarImages[i].gameObject.SetActive(true);
                }
            }
            else
            {
                if (playerNameTexts != null && i < playerNameTexts.Length && playerNameTexts[i] != null)
                {
                    playerNameTexts[i].text = "";
                    playerNameTexts[i].gameObject.SetActive(true);
                }

                if (playerAvatarImages != null && i < playerAvatarImages.Length && playerAvatarImages[i] != null)
                {
                    playerAvatarImages[i].sprite = defaultAvatarSprite;
                    playerAvatarImages[i].gameObject.SetActive(true);
                }
            }
        }
    }

    private Sprite GetAvatarSprite(FlexData avatarData)
    {
        if (avatarData == null || avatarDatabase == null)
            return defaultAvatarSprite;

        string avatarKey = avatarData["Appearance"]["Selected"].asString;

        if (string.IsNullOrEmpty(avatarKey))
        {
            avatarKey = "Avatar01";
        }

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);

        return sprite != null ? sprite : defaultAvatarSprite;
    }

    private IEnumerator WaitForGameSession()
    {
        float timeout = 20f;

        while (!TetraServer.HasGameSession && timeout > 0)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (!TetraServer.HasGameSession)
        {
            Debug.LogError("[Matchmaking] Session creation timed out!");
            CancelMatchmaking();
            yield break;
        }

        CleanupLobby();
        isMatching = false;
        SceneManager.LoadScene("GameScene - Copy");
    }

    public void CancelMatchmaking()
    {
        if (currentLobby != null)
        {
            TetraServer.Match.Cancel((result) =>
            {
                Debug.Log("[Matchmaking] Match cancelled");
                CurrencyManager.Refresh();
            });
        }

        ResetMatchmaking();
    }

    private void ResetMatchmaking()
    {
        isMatching = false;
        timerStarted = false;
        matchTimer = 0f;

        if (matchmakingPanel != null)
        {
            AutoPanelAnimator animator = matchmakingPanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                matchmakingPanel.SetActive(false);
            }
        }

        CleanupLobby();

        CurrencyManager.Refresh();
    }

    private void CleanupLobby()
    {
        if (currentLobby != null)
        {
            currentLobby.OnEnterMember -= OnPlayerJoined;
            currentLobby.OnExitMember -= OnPlayerLeft;
            currentLobby = null;
        }
    }

    private void OnDestroy()
    {
        CleanupLobby();
    }
}
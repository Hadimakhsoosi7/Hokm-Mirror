using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using Tetra.Data;
using System.Collections.Generic;

[System.Serializable]
public class PlayerLobbySlot
{
    public GameObject slotRoot;
    public TMP_Text playerNameText;
    public Image playerAvatarImage;
    public TMP_Text trophyText;
    public TMP_Text xpText;
    public GameObject hostIcon;
}

public class FriendlyMatchUIManager : MonoBehaviour
{
    [Header("Network Manager Reference")]
    public MatchmakingManager networkManager;

    [Header("Panels")]
    public GameObject createJoinPanel;
    public GameObject lobbyPanel;

    [Header("Main Menu Navigation")]
    public GameObject mainMenuPanel;      // <--- این فیلد جدید اضافه شد (برای مخفی کردن منوی اصلی)
    public Button openFriendlyMenuButton;
    public Button backToMainMenuButton;

    [Header("Create/Join Panel Elements")]
    public TMP_InputField joinCodeInput;
    public Button joinButton;
    public Button createButton;

    [Header("Lobby Panel Elements")]
    public TMP_Text roomCodeDisplay;
    public Button startGameButton;
    public Button leaveRoomButton;

    [Header("Game Settings (Host Only)")]
    public Toggle toggle3Hands;
    public Toggle toggle5Hands;
    public Toggle toggle7Hands;

    [Header("Player Slots")]
    public PlayerLobbySlot[] playerSlots;
    public Sprite defaultAvatar;
    public AvatarDatabase avatarDatabase;

    private void Start()
    {
        if (openFriendlyMenuButton != null)
            openFriendlyMenuButton.onClick.AddListener(OpenFriendlyMenu);

        if (backToMainMenuButton != null)
            backToMainMenuButton.onClick.AddListener(CloseFriendlyMenu);

        createButton.onClick.AddListener(OnCreateClicked);
        joinButton.onClick.AddListener(OnJoinClicked);

        leaveRoomButton.onClick.AddListener(OnLeaveClicked);
        startGameButton.onClick.AddListener(OnStartGameClicked);

        // در شروع بازی، پنل دوستانه کامل خاموش باشه
        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
    }

    // باز کردن صفحه بازی دوستانه از منوی اصلی
    public void OpenFriendlyMenu()
    {
        // 1. مخفی کردن منوی اصلی
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        // 2. نمایش پنل ساخت/پیوستن
        ShowPanel(createJoinPanel);

        if (joinCodeInput != null) joinCodeInput.text = "";
    }

    // بستن کامل بخش دوستانه و برگشت به منوی اصلی
    public void CloseFriendlyMenu()
    {
        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);

        // نمایش مجدد منوی اصلی
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);
    }

    private void OnCreateClicked()
    {
        int handsCount = 5;
        if (toggle3Hands != null && toggle3Hands.isOn) handsCount = 3;
        if (toggle7Hands != null && toggle7Hands.isOn) handsCount = 7;

        string randomCode = UnityEngine.Random.Range(1000, 9999).ToString();
        roomCodeDisplay.text = randomCode;

        ShowPanel(lobbyPanel);
        networkManager.StartFriendlyMatchNetwork(randomCode, handsCount, true, OnLobbyUpdated);
    }

    private void OnJoinClicked()
    {
        string code = joinCodeInput.text.Trim();
        if (string.IsNullOrEmpty(code) || code.Length != 4)
        {
            Debug.LogWarning("شماره میز باید ۴ رقم باشد!");
            return;
        }

        roomCodeDisplay.text = code;

        if (toggle3Hands != null) toggle3Hands.interactable = false;
        if (toggle5Hands != null) toggle5Hands.interactable = false;
        if (toggle7Hands != null) toggle7Hands.interactable = false;

        ShowPanel(lobbyPanel);
        networkManager.StartFriendlyMatchNetwork(code, 5, false, OnLobbyUpdated);
    }

    private void OnLeaveClicked()
    {
        networkManager.CancelMatchmaking();
        ShowPanel(createJoinPanel);
    }

    private void OnStartGameClicked()
    {
        Debug.Log("درخواست شروع بازی...");
    }

    public void OnLobbyUpdated(TetraServer.Lobby lobby)
    {
        List<TetraServer.Lobby.Member> members = lobby.Members;

        for (int i = 0; i < 4; i++)
        {
            if (i < members.Count)
            {
                var member = members[i];
                var info = member.AccountInfo;

                playerSlots[i].slotRoot.SetActive(true);
                playerSlots[i].playerNameText.text = info?.Nickname ?? "بازیکن";

                if (info?.Avatar != null)
                {
                    string avatarKey = info.Avatar["Appearance"]["Selected"].asString;
                    playerSlots[i].playerAvatarImage.sprite = avatarDatabase.GetSprite(avatarKey) ?? defaultAvatar;
                }

                if (playerSlots[i].trophyText != null) playerSlots[i].trophyText.text = "0";
                if (playerSlots[i].xpText != null) playerSlots[i].xpText.text = "XP: 0";

                if (playerSlots[i].hostIcon != null)
                    playerSlots[i].hostIcon.SetActive(i == 0);
            }
            else
            {
                playerSlots[i].playerNameText.text = "در حال انتظار...";
                playerSlots[i].playerAvatarImage.sprite = defaultAvatar;
                if (playerSlots[i].trophyText != null) playerSlots[i].trophyText.text = "";
                if (playerSlots[i].xpText != null) playerSlots[i].xpText.text = "";
                if (playerSlots[i].hostIcon != null) playerSlots[i].hostIcon.SetActive(false);
            }
        }
    }

    private void ShowPanel(GameObject panelToShow)
    {
        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
        panelToShow.SetActive(true);
    }
}
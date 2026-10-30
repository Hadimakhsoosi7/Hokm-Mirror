using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using Tetra.Data;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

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
    public static FriendlyMatchUIManager Instance { get; private set; }

    [Header("Level Lock Settings")]
    public int requiredLevel = 3;
    public GameObject lockedWarningPanel;
    public TMP_Text lockedTitleText;
    public TMP_Text lockedStatusText;

    [Header("Network Manager Reference")]
    public MatchmakingManager networkManager;

    [Header("Panels")]
    public GameObject createJoinPanel;
    public GameObject lobbyPanel;

    [Header("Main Menu Navigation")]
    public GameObject mainMenuPanel;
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

    // دکمه اشتراک‌گذاری کد خارج از بازی (Native Share)
    public Button shareCodeButton;

    // 🟢 دکمه جدید اشتراک‌گذاری در چت داخل بازی
    [Header("In-Game Chat Share")]
    public Button shareToInGameChatButton;

    [Header("Game Settings (Host Only)")]
    public Toggle toggle1Hands;
    public Toggle toggle3Hands;
    public Toggle toggle5Hands;
    public Toggle toggle7Hands;

    [Header("Swap Settings (Host Only)")]
    public Button swapButtonRight;
    public Button swapButtonLeft;

    [Header("Resume Active Room Elements")]
    public GameObject resumeRoomPanel;
    public TMP_Text resumeRoomCodeText;
    public Button resumeRoomButton;
    public Button clearResumeButton;

    [Header("Player Slots")]
    public PlayerLobbySlot[] playerSlots;
    public Sprite defaultAvatar;
    public AvatarDatabase avatarDatabase;

    [Header("Free Rooms Display")]
    public TMP_Text freeRoomsCountText;

    [Header("Premium Settings")]
    public GameObject goldenPathPanel;

    private string lastActiveRoomCode = "";
    private bool isHostActiveRoom = false;
    private Entity friendlyMatchEntity;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void JoinFromInvite(string code)
    {
        if (ChatRoomUI.Instance != null)
            ChatRoomUI.Instance.CloseChatUI();

        FooterMenu.Instance?.OnHomeClicked();
        OpenFriendlyMenu();

        if (joinCodeInput != null) joinCodeInput.text = code;
        OnJoinClicked();
    }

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

        // دکمه دعوت خارج از بازی
        if (shareCodeButton != null)
            shareCodeButton.onClick.AddListener(OnShareClicked);

        // 🟢 وصل کردن دکمه دعوت داخل بازی به متد مربوطه
        if (shareToInGameChatButton != null)
            shareToInGameChatButton.onClick.AddListener(OnShareToInGameChatClicked);

        if (resumeRoomButton != null)
            resumeRoomButton.onClick.AddListener(OnResumeRoomClicked);

        if (clearResumeButton != null)
            clearResumeButton.onClick.AddListener(ClearActiveRoom);

        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);

        if (toggle1Hands != null) toggle1Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_1"); });
        if (toggle3Hands != null) toggle3Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_3"); });
        if (toggle5Hands != null) toggle5Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_5"); });
        if (toggle7Hands != null) toggle7Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_7"); });

        if (swapButtonRight != null) swapButtonRight.onClick.AddListener(() => OnSwapClicked(1));
        if (swapButtonLeft != null) swapButtonLeft.onClick.AddListener(() => OnSwapClicked(2));

        if (swapButtonRight != null) swapButtonRight.gameObject.SetActive(false);
        if (swapButtonLeft != null) swapButtonLeft.gameObject.SetActive(false);
    }

    // 🟢 متد جدید برای دکمه دعوت داخل چت بازی
    private void OnShareToInGameChatClicked()
    {
        string currentCode = roomCodeDisplay.text;

        // اگر هنوز کدی نداریم کاری نکن
        if (string.IsNullOrEmpty(currentCode)) return;

        // فراخوانی متدی که در ChatRoomUI نوشتیم تا چت را باز کند و متن را جایگذاری کند
        if (ChatRoomUI.Instance != null)
        {
            ChatRoomUI.Instance.OpenChatWithInvite(currentCode);
        }
        else
        {
            Debug.LogWarning("ChatRoomUI Instance is null! مطمئن شوید سیستم چت در صحنه وجود دارد.");
        }
    }

    // این همون متد قبلی برای دعوت خارج از بازیه که تغییرش ندادیم
    private void OnShareClicked()
    {
        string currentCode = roomCodeDisplay.text;

        if (string.IsNullOrEmpty(currentCode)) return;

        string shareMessage = $"🎮 سلام! بیا تو میز من با هم یه دست حکم مشتی بزنیم! 🃏\n\n" +
                              $"✨ کد میز دوستانه من: {currentCode}\n\n" +
                              $"منتظرتم، زود بیا! 🏃‍♂️\n\n" +
                              $"📥 دانلود «حکم باز» از بازار:\nhttps://cafebazaar.ir/app/Com.awringames.Hokmbaz\n\n" +
                              $"📥 دانلود «حکم باز» از مایکت:\nhhttps://myket.ir/app/Com.awringames.Hokmbaz";

        new NativeShare()
            .SetSubject("دعوت به بازی حکم باز 🃏")
            .SetText(shareMessage)
            .Share();
    }

    private void OnSwapClicked(int swapType)
    {
        if (!isHostActiveRoom || networkManager == null) return;

        networkManager.SendLobbyMessage("SWAP_PLAYERS_" + swapType);
        networkManager.ProcessLocalSwap(swapType);
    }

    private void InitEntity()
    {
        if (friendlyMatchEntity == null)
        {
            friendlyMatchEntity = TetraServer.EntityManager.GetEntity("FriendlyMatch", "Manager");
        }
    }

    public void OpenFriendlyMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        ShowPanel(createJoinPanel);

        if (joinCodeInput != null) joinCodeInput.text = "";

        UpdateFreeRoomsDisplay();

        CheckForActiveRoom();
    }

    private void CheckForActiveRoom()
    {
        InitEntity();
        if (friendlyMatchEntity == null) return;

        friendlyMatchEntity.RPC("GetActiveRoomCode", (callback) =>
        {
            if (callback.Success)
            {
                JObject json = JObject.Parse(callback.Value);
                if ((bool)json["success"])
                {
                    lastActiveRoomCode = (string)json["roomCode"];

                    if (json["isHost"] != null)
                        isHostActiveRoom = (bool)json["isHost"];

                    if (!string.IsNullOrEmpty(lastActiveRoomCode))
                    {
                        friendlyMatchEntity.RPC("ValidateRoomCode", (valCallback) =>
                        {
                            if (valCallback.Success)
                            {
                                JObject valJson = JObject.Parse(valCallback.Value);
                                if ((bool)valJson["success"])
                                {
                                    if (resumeRoomPanel != null) AutoPanelAnimator.OpenPopup(resumeRoomPanel);
                                    if (resumeRoomCodeText != null) resumeRoomCodeText.text = "کد میز: " + lastActiveRoomCode;
                                }
                                else
                                {
                                    friendlyMatchEntity.RPC("ClearActiveRoomCode");
                                    lastActiveRoomCode = "";
                                    isHostActiveRoom = false;
                                    if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);
                                }
                            }
                        }, lastActiveRoomCode);
                    }
                    else
                    {
                        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);
                    }
                }
            }
            else
            {
                Debug.LogError("خطا در دریافت کد میز از سرور: " + callback.Error);
            }
        });
    }

    public void CloseFriendlyMenu()
    {
        AutoPanelAnimator.ClosePopup(createJoinPanel);
        AutoPanelAnimator.ClosePopup(lobbyPanel);

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    private bool creatingRoom;

    private void OnCreateClicked()
    {
        int handsCount = 5;
        if (toggle1Hands != null && toggle1Hands.isOn) handsCount = 1;
        else if (toggle3Hands != null && toggle3Hands.isOn) handsCount = 3;
        if (toggle7Hands != null && toggle7Hands.isOn) handsCount = 7;
        CreateRoom(handsCount, null, null);
    }

    public void CreateRoomFromChat(System.Action<string> publishInvite, System.Action completed)
    {
        CreateRoom(5, publishInvite, completed);
    }

    public void ShowChatActionNotice(string message)
    {
        if (lockedWarningPanel == null) { Debug.LogWarning(message, this); return; }
        if (lockedTitleText != null) lockedTitleText.text = "بازی دوستانه";
        if (lockedStatusText != null) lockedStatusText.text = message;
        AutoPanelAnimator.OpenPopup(lockedWarningPanel);
        lockedWarningPanel.transform.SetAsLastSibling();
    }

    private void CreateRoom(int handsCount, System.Action<string> publishInvite, System.Action completed)
    {
        if (creatingRoom)
        { completed?.Invoke(); return; }
        if (TetraServer.IsConnected &&
            TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) <= 0 &&
            TetraServer.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asIntDef(0) >= 5)
        {
            if (goldenPathPanel != null)
            {
                goldenPathPanel.SetActive(true);
                goldenPathPanel.transform.SetAsLastSibling();
            }
            else ShowChatActionNotice("میز رایگان باقی نمانده است؛ اشتراک طلایی لازم است.");
            completed?.Invoke();
            return;
        }
        if (ProgressManager.CurrentLevel < requiredLevel)
        {
            ShowChatActionNotice($"ساخت میز دوستانه در سطح {requiredLevel} باز می‌شود.");
            completed?.Invoke(); return;
        }
        if (!TetraServer.IsConnected || networkManager == null || networkManager.isMatching)
        {
            ShowChatActionNotice("برای ساخت میز به سرور متصل باشید و ابتدا از میز فعلی خارج شوید.");
            completed?.Invoke(); return;
        }
        InitEntity();
        if (friendlyMatchEntity == null)
        { ShowChatActionNotice("ارتباط با بخش بازی دوستانه برقرار نشد."); completed?.Invoke(); return; }
        creatingRoom = true;
        if (createButton != null) createButton.interactable = false;
        try
        {
            // The server enforces the free-room quota and premium entitlement.
            friendlyMatchEntity.RPC("GenerateRoomCode", callback =>
            {
                try
                {
                    if (this == null) return;
                    if (!callback.Success)
                    { ShowChatActionNotice("ساخت میز انجام نشد؛ اتصال را بررسی کنید."); return; }
                    var json = JObject.Parse(callback.Value);
                    if (json["success"]?.Value<bool>() != true)
                    {
                        if ((string)json["error"] == "PremiumRequired" && goldenPathPanel != null)
                        { goldenPathPanel.SetActive(true); goldenPathPanel.transform.SetAsLastSibling(); }
                        else ShowChatActionNotice((string)json["error"] == "PremiumRequired"
                            ? "میز رایگان باقی نمانده است؛ اشتراک طلایی لازم است." : "ساخت میز انجام نشد.");
                        return;
                    }
                    string code = (string)json["roomCode"];
                    if (string.IsNullOrEmpty(code))
                    { ShowChatActionNotice("کد میز از سرور دریافت نشد."); return; }
                    roomCodeDisplay.text = code;
                    lastActiveRoomCode = code;
                    isHostActiveRoom = true;
                    if (publishInvite != null)
                    {
                        // Dispatch to the captured chat before changing the visible screen.
                        try { publishInvite(code); }
                        catch (System.Exception error) { Debug.LogException(error); ShowChatActionNotice("دعوت ارسال نشد. کد میز: " + code); }
                        ChatRoomUI.Instance?.HideForFriendlyRoom();
                        FooterMenu.Instance?.OnHomeClicked();
                        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
                    }
                    startGameButton.gameObject.SetActive(true);
                    SetTogglesInteractable(true);
                    if (toggle1Hands != null) toggle1Hands.isOn = handsCount == 1;
                    if (toggle3Hands != null) toggle3Hands.isOn = handsCount == 3;
                    if (toggle5Hands != null) toggle5Hands.isOn = handsCount == 5;
                    if (toggle7Hands != null) toggle7Hands.isOn = handsCount == 7;
                    ShowPanel(lobbyPanel);
                    networkManager.StartFriendlyMatchNetwork(code, handsCount, true, OnLobbyUpdated);
                    UpdateFreeRoomsDisplay();
                }
                catch (System.Exception error)
                { Debug.LogException(error); ShowChatActionNotice("پاسخ ساخت میز قابل پردازش نبود؛ پیش از تکرار، میز فعال را بررسی کنید."); }
                finally
                {
                    creatingRoom = false;
                    if (this != null && createButton != null) createButton.interactable = true;
                    completed?.Invoke();
                }
            }, handsCount);
        }
        catch (System.Exception error)
        {
            creatingRoom = false;
            if (createButton != null) createButton.interactable = true;
            completed?.Invoke();
            Debug.LogException(error);
            ShowChatActionNotice("درخواست ساخت میز ارسال نشد.");
        }
    }

    private void OnJoinClicked()
    {
        string code = joinCodeInput.text.Trim();
        if (string.IsNullOrEmpty(code) || code.Length != 4)
        {
            Debug.LogWarning("شماره میز باید ۴ رقم باشد!");
            return;
        }

        lastActiveRoomCode = code;

        InitEntity();
        if (friendlyMatchEntity == null) return;

        joinButton.interactable = false;

        friendlyMatchEntity.RPC("ValidateRoomCode", (callback) =>
        {
            joinButton.interactable = true;

            if (callback.Success)
            {
                JObject json = JObject.Parse(callback.Value);
                if ((bool)json["success"])
                {
                    roomCodeDisplay.text = code;
                    startGameButton.gameObject.SetActive(false);
                    SetTogglesInteractable(false);

                    if (swapButtonRight != null) swapButtonRight.gameObject.SetActive(false);
                    if (swapButtonLeft != null) swapButtonLeft.gameObject.SetActive(false);

                    int serverHands = 5;
                    if (json["handsCount"] != null)
                    {
                        serverHands = (int)json["handsCount"];
                    }

                    Hokm.HokmMatchConfig.I.ApplyRules("Friendly", serverHands, true);

                    if (serverHands == 1 && toggle1Hands != null) toggle1Hands.isOn = true;
                    else if (serverHands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
                    else if (serverHands == 5 && toggle5Hands != null) toggle5Hands.isOn = true;
                    else if (serverHands == 7 && toggle7Hands != null) toggle7Hands.isOn = true;

                    friendlyMatchEntity.RPC("SaveActiveRoomCode", code, false);
                    isHostActiveRoom = false;

                    ShowPanel(lobbyPanel);
                    networkManager.StartFriendlyMatchNetwork(code, serverHands, false, OnLobbyUpdated);
                }
                else
                {
                    Debug.LogWarning("کد وارد شده معتبر نیست یا سازنده میز را لغو کرده است!");
                }
            }
        }, code);
    }

    private void OnResumeRoomClicked()
    {
        if (string.IsNullOrEmpty(lastActiveRoomCode)) return;

        InitEntity();
        if (friendlyMatchEntity == null) return;

        resumeRoomButton.interactable = false;

        friendlyMatchEntity.RPC("ValidateRoomCode", (callback) =>
        {
            resumeRoomButton.interactable = true;

            if (callback.Success)
            {
                JObject json = JObject.Parse(callback.Value);
                if ((bool)json["success"])
                {
                    roomCodeDisplay.text = lastActiveRoomCode;
                    startGameButton.gameObject.SetActive(isHostActiveRoom);
                    SetTogglesInteractable(isHostActiveRoom);

                    int serverHands = 5;
                    if (json["handsCount"] != null)
                    {
                        serverHands = (int)json["handsCount"];
                    }

                    Hokm.HokmMatchConfig.I.ApplyRules("Friendly", serverHands, true);

                    if (serverHands == 1 && toggle1Hands != null) toggle1Hands.isOn = true;
                    else if (serverHands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
                    else if (serverHands == 5 && toggle5Hands != null) toggle5Hands.isOn = true;
                    else if (serverHands == 7 && toggle7Hands != null) toggle7Hands.isOn = true;

                    ShowPanel(lobbyPanel);
                    networkManager.StartFriendlyMatchNetwork(lastActiveRoomCode, serverHands, false, OnLobbyUpdated);
                }
                else
                {
                    Debug.LogWarning("میز قبلی شما دیگر معتبر نیست.");
                    ClearActiveRoom();
                }
            }
        }, lastActiveRoomCode);
    }

    public void SyncHandsUI(int hands)
    {
        if (hands == 1 && toggle1Hands != null) toggle1Hands.isOn = true;
        else if (hands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
        else if (hands == 5 && toggle5Hands != null) toggle5Hands.isOn = true;
        else if (hands == 7 && toggle7Hands != null) toggle7Hands.isOn = true;
    }

    private void OnLeaveClicked()
    {
        try
        {
            if (networkManager != null) networkManager.CancelMatchmaking();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Network cancel skipped: " + e.Message);
        }

        ClearActiveRoom();
        CloseFriendlyMenu();
    }

    private void ClearActiveRoom()
    {
        InitEntity();

        if (friendlyMatchEntity != null && !string.IsNullOrEmpty(lastActiveRoomCode))
        {
            friendlyMatchEntity.RPC("DestroyRoom", (callback) =>
            {
                Debug.Log("میز با موفقیت در سرور از بین رفت.");
            }, lastActiveRoomCode);
        }

        lastActiveRoomCode = "";
        isHostActiveRoom = false;

        if (resumeRoomPanel != null)
        {
            resumeRoomPanel.SetActive(false);
        }
    }

    private void SetTogglesInteractable(bool state)
    {
        if (toggle1Hands != null) toggle1Hands.interactable = state;
        if (toggle3Hands != null) toggle3Hands.interactable = state;
        if (toggle5Hands != null) toggle5Hands.interactable = state;
        if (toggle7Hands != null) toggle7Hands.interactable = state;
    }

    private void OnStartGameClicked()
    {
        Debug.Log("درخواست شروع بازی ارسال شد...");

        if (networkManager != null)
        {
            startGameButton.interactable = false;

            networkManager.SendLobbyMessage("PLAY_WITH_BOT");

            if (isHostActiveRoom && friendlyMatchEntity != null && !string.IsNullOrEmpty(lastActiveRoomCode))
            {
                friendlyMatchEntity.RPC("DestroyRoom", null, lastActiveRoomCode);
            }
        }
    }

    private void UpdateFreeRoomsDisplay()
    {
        if (freeRoomsCountText == null) return;

        try
        {
            bool isPremium = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) > 0;

            if (isPremium)
            {
                freeRoomsCountText.text = "";
            }
            else
            {
                int freeRoomsCreated = TetraServer.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asIntDef(0);
                int remaining = 5 - freeRoomsCreated;

                if (remaining <= 0)
                {
                    freeRoomsCountText.text = "";
                }
                else
                {
                    freeRoomsCountText.text = $"میزهای رایگان باقیمانده: {remaining}";
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("خطا در خواندن اطلاعات پریمیوم/میز: " + e.Message);
            freeRoomsCountText.text = "";
        }
    }

    public void OnLobbyUpdated(TetraServer.Lobby lobby)
    {
        List<TetraServer.Lobby.Member> members = lobby.Members;

        for (int i = 0; i < 4; i++)
        {
            playerSlots[i].playerNameText.text = "ربات";
            playerSlots[i].playerAvatarImage.sprite = defaultAvatar;
            if (playerSlots[i].trophyText != null) playerSlots[i].trophyText.text = "";
            if (playerSlots[i].xpText != null) playerSlots[i].xpText.text = "";
            if (playerSlots[i].hostIcon != null) playerSlots[i].hostIcon.SetActive(false);
        }

        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            var info = member.AccountInfo;

            int seat = i;

            try
            {
                if (member.InputFlexData != null)
                {
                    int tempSeat = member.InputFlexData["Seat"].asIntDef(i);

                    if (tempSeat >= 0 && tempSeat <= 3)
                    {
                        seat = tempSeat;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("خطا در خواندن جایگاه صندلی بازیکن: " + ex.Message);
                seat = i;
            }

            playerSlots[seat].slotRoot.SetActive(true);
            string pName = info?.Nickname ?? "بازیکن";

            if (pName.ToLower().StartsWith("player"))
            {
                pName = "ربات";
            }

            playerSlots[seat].playerNameText.text = pName;

            if (info?.Avatar != null)
            {
                string avatarKey = info.Avatar["Appearance"]["Selected"].asString;
                playerSlots[seat].playerAvatarImage.sprite = avatarDatabase.GetSprite(avatarKey) ?? defaultAvatar;
            }

            if (playerSlots[seat].trophyText != null) playerSlots[seat].trophyText.text = "0";
            if (playerSlots[seat].xpText != null) playerSlots[seat].xpText.text = "XP: 0";

            if (playerSlots[seat].hostIcon != null)
                playerSlots[seat].hostIcon.SetActive(i == 0);
        }

        string currentCode = roomCodeDisplay.text;
        if (!string.IsNullOrEmpty(currentCode))
        {
            InitEntity();
            if (friendlyMatchEntity != null)
            {
                friendlyMatchEntity.RPC("ValidateRoomCode", (callback) =>
                {
                    if (callback.Success)
                    {
                        JObject json = JObject.Parse(callback.Value);
                        if (!(bool)json["success"])
                        {
                            Debug.LogWarning("سازنده از میز خارج شد. لابی متلاشی گردید.");
                            OnLeaveClicked();
                        }
                    }
                }, currentCode);
            }
        }
    }

    private void ShowPanel(GameObject panelToShow)
    {
        if (createJoinPanel != panelToShow) AutoPanelAnimator.ClosePopup(createJoinPanel);
        if (lobbyPanel != panelToShow) AutoPanelAnimator.ClosePopup(lobbyPanel);
        var animator = panelToShow.GetComponent<AutoPanelAnimator>();
        if (animator != null) animator.playSounds = true;
        AutoPanelAnimator.OpenPopup(panelToShow);
    }
}

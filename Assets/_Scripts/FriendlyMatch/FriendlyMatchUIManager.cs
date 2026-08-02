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

    // 🟢 دکمه جدید اشتراک‌گذاری کد
    public Button shareCodeButton;

    [Header("Game Settings (Host Only)")]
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

        // 🟢 وصل کردن دکمه اشتراک‌گذاری
        if (shareCodeButton != null)
            shareCodeButton.onClick.AddListener(OnShareClicked);

        if (resumeRoomButton != null)
            resumeRoomButton.onClick.AddListener(OnResumeRoomClicked);

        if (clearResumeButton != null)
            clearResumeButton.onClick.AddListener(ClearActiveRoom);

        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);

        if (toggle3Hands != null) toggle3Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_3"); });
        if (toggle5Hands != null) toggle5Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_5"); });
        if (toggle7Hands != null) toggle7Hands.onValueChanged.AddListener((isOn) => { if (isOn && isHostActiveRoom && networkManager != null) networkManager.SendLobbyMessage("SYNC_HANDS_7"); });

        if (swapButtonRight != null) swapButtonRight.onClick.AddListener(() => OnSwapClicked(1));
        if (swapButtonLeft != null) swapButtonLeft.onClick.AddListener(() => OnSwapClicked(2));
    }

    // 🟢 متد جدید برای باز کردن منوی Share گوشی
    private void OnShareClicked()
    {
        string currentCode = roomCodeDisplay.text;

        // اگر هنوز کدی نداریم، کاری انجام نده
        if (string.IsNullOrEmpty(currentCode)) return;

        // متن جذاب، داینامیک و همراه با ایموجی برای دعوت دوستان
        string shareMessage = $"🎮 سلام! بیا تو میز من با هم یه دست حکم مشتی بزنیم! 🃏\n\n" +
                              $"✨ کد میز دوستانه من: {currentCode}\n\n" +
                              $"منتظرتم، زود بیا! 🏃‍♂️\n\n" +
                              $"📥 دانلود «حکم باز» از بازار:\nhttps://cafebazaar.ir/app/Com.awringames.Hokmbaz\n\n" +
                              $"📥 دانلود «حکم باز» از مایکت:\nhhttps://myket.ir/app/Com.awringames.Hokmbaz";

        // فراخوانی NativeShare
        new NativeShare()
            .SetSubject("دعوت به بازی حکم باز 🃏")
            .SetText(shareMessage)
            .Share();
    }

    private void OnSwapClicked(int swapType)
    {
        if (!isHostActiveRoom || networkManager == null) return;

        // ۱. ارسال پیام به سرور و بقیه بازیکن‌ها
        networkManager.SendLobbyMessage("SWAP_PLAYERS_" + swapType);

        // ۲. 🟢 انجام آنی عملیات جابجایی روی گوشی خود هاست (چون فرستنده پیام خودش را دریافت نمی‌کند!)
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
        // 🟢 ۱. بررسی سطح بازیکن قبل از هر کاری
        if (ProgressManager.CurrentLevel < requiredLevel)
        {
            if (lockedWarningPanel != null)
            {
                lockedWarningPanel.SetActive(true);

                if (lockedTitleText != null)
                    lockedTitleText.text = "نیازمند سطح بیشتر";

                if (lockedStatusText != null)
                    lockedStatusText.text = $"بخش بازی دوستانه در سطح {requiredLevel} باز می‌شود.";

                AutoPanelAnimator animator = lockedWarningPanel.GetComponent<AutoPanelAnimator>();
                if (animator != null)
                {
                    animator.animType = AutoPanelAnimator.AnimType.PopBounce;
                }
            }
            else
            {
                Debug.LogWarning("پنل اخطار سطح (LockedWarningPanel) به UIManager متصل نشده است!");
            }

            return; 
        }

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);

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

                    // گرفتن وضعیت هاست از دیتای قبلی
                    if (json["isHost"] != null)
                        isHostActiveRoom = (bool)json["isHost"];

                    if (!string.IsNullOrEmpty(lastActiveRoomCode))
                    {
                        // 🟢 جدید: بررسی می‌کنیم که آیا این میز هنوز توی سرور وجود داره یا استارت خورده و پاک شده؟
                        friendlyMatchEntity.RPC("ValidateRoomCode", (valCallback) =>
                        {
                            if (valCallback.Success)
                            {
                                JObject valJson = JObject.Parse(valCallback.Value);
                                if ((bool)valJson["success"])
                                {
                                    // میز هنوز باز و معتبره
                                    if (resumeRoomPanel != null) resumeRoomPanel.SetActive(true);
                                    if (resumeRoomCodeText != null) resumeRoomCodeText.text = "کد میز: " + lastActiveRoomCode;
                                }
                                else
                                {
                                    // میز توی سرور پاک شده (بازی قبلاً استارت خورده بوده)
                                    // پس حافظه لوکال سرور این کاربر رو هم پاک می‌کنیم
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
        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    private void OnCreateClicked()
    {
        int handsCount = 5;
        if (toggle3Hands != null && toggle3Hands.isOn) handsCount = 3;
        if (toggle7Hands != null && toggle7Hands.isOn) handsCount = 7;

        startGameButton.gameObject.SetActive(true);
        SetTogglesInteractable(true);

        if (swapButtonRight != null) swapButtonRight.gameObject.SetActive(true);
        if (swapButtonLeft != null) swapButtonLeft.gameObject.SetActive(true);

        InitEntity();
        if (friendlyMatchEntity != null)
        {
            friendlyMatchEntity.RPC("GenerateRoomCode", (callback) =>
            {
                if (callback.Success)
                {
                    JObject json = JObject.Parse(callback.Value);

                    if ((bool)json["success"])
                    {
                        string generatedCode = (string)json["roomCode"];
                        roomCodeDisplay.text = generatedCode;

                        lastActiveRoomCode = generatedCode;
                        isHostActiveRoom = true;

                        ShowPanel(lobbyPanel);
                        networkManager.StartFriendlyMatchNetwork(generatedCode, handsCount, true, OnLobbyUpdated);

                        UpdateFreeRoomsDisplay();
                    }
                    else
                    {
                        if (json["error"] != null && (string)json["error"] == "PremiumRequired")
                        {
                            Debug.Log("محدودیت میز رایگان تمام شده است. در حال باز کردن پنل اشتراک طلایی...");

                            if (goldenPathPanel != null)
                            {
                                goldenPathPanel.SetActive(true);
                            }
                            else
                            {
                                Debug.LogWarning("پنل اشتراک طلایی (goldenPathPanel) در اینسپکتور اختصاص داده نشده است!");
                            }

                            startGameButton.gameObject.SetActive(false);
                            SetTogglesInteractable(false);
                        }
                    }
                }
            }, handsCount);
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

                    // --- مخفی کردن دکمه‌های جابجایی برای مهمان ---
                    if (swapButtonRight != null) swapButtonRight.gameObject.SetActive(false);
                    if (swapButtonLeft != null) swapButtonLeft.gameObject.SetActive(false);

                    int serverHands = 5;
                    if (json["handsCount"] != null)
                    {
                        serverHands = (int)json["handsCount"];
                    }

                    Hokm.HokmMatchConfig.I.WinsNeeded = serverHands;

                    if (serverHands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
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

                    // --- نمایش یا مخفی کردن دکمه‌های جابجایی بر اساس وضعیت کاربر ---
                    if (swapButtonRight != null) swapButtonRight.gameObject.SetActive(isHostActiveRoom);
                    if (swapButtonLeft != null) swapButtonLeft.gameObject.SetActive(isHostActiveRoom);

                    int serverHands = 5;
                    if (json["handsCount"] != null)
                    {
                        serverHands = (int)json["handsCount"];
                    }

                    Hokm.HokmMatchConfig.I.WinsNeeded = serverHands;

                    if (serverHands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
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
        if (hands == 3 && toggle3Hands != null) toggle3Hands.isOn = true;
        else if (hands == 5 && toggle5Hands != null) toggle5Hands.isOn = true;
        else if (hands == 7 && toggle7Hands != null) toggle7Hands.isOn = true;
    }

    private void OnLeaveClicked()
    {
        // ۱. توقف سرچ در شبکه (داخل try-catch تا اگر ارور داد بقیه کدها متوقف نشوند)
        try
        {
            if (networkManager != null) networkManager.CancelMatchmaking();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Network cancel skipped: " + e.Message);
        }

        // ۲. از بین بردن میز در سرور و پاک کردن دیتای لوکال
        ClearActiveRoom();

        // ۳. بستن پنل‌های بازی دوستانه (حالا ۱۰۰٪ اجرا می‌شود)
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

            int seat = i; // پیش‌فرض همون ایندکس لیست است (۰، ۱، ۲، ۳)

            // --- این بخش ایمن جایگزین کدهای کامنت شده شما می‌شود ---
            try
            {
                if (member.InputFlexData != null)
                {
                    // با دستور asIntDef، اگر متغیر Seat در سرور هنوز ساخته نشده باشه یا نال باشه،
                    // ارور نمی‌ده و همون مقدار i رو برمی‌گردونه.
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
                seat = i; // در صورت بروز هر مشکلی، بازیکن در جای امن خودش می‌نشیند
            }
            // -------------------------------------------------------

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
        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
        panelToShow.SetActive(true);
    }
}
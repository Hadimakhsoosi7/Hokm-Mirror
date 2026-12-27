using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using Tetra.Data;
using Tetra.Voice;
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
    [SerializeField] private Button voiceSwitch;
    [SerializeField] private Image voiceTrack;
    [SerializeField] private RectTransform voiceKnob;
    private string voiceRoom;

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
    private static bool UsesTeamLobby => MatchmakingManager.UsesTeamLobby;
    private static int DefaultHands => UsesTeamLobby ? 1 : 5;
    private static string ReadRoomMethod => UsesTeamLobby ? "ReadFriendlyRoom" : "ValidateRoomCode";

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

        // Back in the menu, so the previous friendly match no longer blocks other voice rooms.
        VoiceChatManager.Instance?.SetFriendlyMode(false);

        createJoinPanel.SetActive(false);
        lobbyPanel.SetActive(false);
        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);

        if (voiceSwitch != null) voiceSwitch.onClick.AddListener(ToggleRoomVoice);
        BindHands(toggle1Hands, 1);
        BindHands(toggle3Hands, 3);
        BindHands(toggle5Hands, 5);
        BindHands(toggle7Hands, 7);
        SyncHandsUI(DefaultHands);
        if (!UsesTeamLobby) { RefreshControls(); return; }

        if (swapButtonRight != null) swapButtonRight.onClick.AddListener(() => SwapSeats(2, 1));
        if (swapButtonLeft != null) swapButtonLeft.onClick.AddListener(() => SwapSeats(2, 3));
        for (int i = 0; i < playerSlots.Length; i++)
        {
            int seat = i;
            var root = playerSlots[i].slotRoot;
            var button = root.GetComponent<UnityEngine.UI.Button>() ?? root.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = root.GetComponent<UnityEngine.UI.Image>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectSeat(seat));
            seatButtons[i] = button;
        }
        RefreshControls();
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
            GameLog.LogWarning("ChatRoomUI Instance is null! مطمئن شوید سیستم چت در صحنه وجود دارد.");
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
                              $"📥 دانلود «حکم باز» از مایکت:\nhttps://myket.ir/app/Com.awringames.Hokmbaz";

        new NativeShare()
            .SetSubject(RTLLocalizationStudio.SourceTextIndex.Translate("دعوت به بازی حکم باز 🃏"))
            .SetText(RTLLocalizationStudio.SourceTextIndex.Translate(shareMessage))
            .Share();
    }

    private void InitEntity()
    {
        if (friendlyMatchEntity == null)
        {
            friendlyMatchEntity = TetraServer.EntityManager.GetEntity(ServerEntities.FriendlyMatch, ServerEntities.Manager);
        }
    }

    public void OpenFriendlyMenu()
    {
        if (inRoom) { ShowPanel(lobbyPanel); return; }
        if (joiningRoom || creatingRoom) return;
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
        int request = ++roomEpoch;
        friendlyMatchEntity.RPC("GetActiveRoomCode", callback =>
        {
            if (this == null || request != roomEpoch || !callback.Success) return;
            var result = JObject.Parse(callback.Value);
            lastActiveRoomCode = (string)result["roomCode"] ?? "";
            isHostActiveRoom = (bool?)result["isHost"] == true;
            if (resumeRoomPanel == null) return;
            if (lastActiveRoomCode.Length == 0) { resumeRoomPanel.SetActive(false); return; }
            if (resumeRoomCodeText != null) resumeRoomCodeText.text = "کد میز: " + lastActiveRoomCode;
            AutoPanelAnimator.OpenPopup(resumeRoomPanel);
        });
    }

    public void CloseFriendlyMenu()
    {
        if (!inRoom)
        {
            roomEpoch++;
            joiningRoom = false;
            joinButton.interactable = true;
        }
        AutoPanelAnimator.ClosePopup(createJoinPanel);
        AutoPanelAnimator.ClosePopup(lobbyPanel);

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    private bool creatingRoom;

    private void OnCreateClicked()
    {
        CreateRoom(null, null);
    }

    public void CreateRoomFromChat(System.Action<string> publishInvite, System.Action completed)
    {
        CreateRoom(publishInvite, completed);
    }

    public void ShowChatActionNotice(string message)
    {
        if (lockedWarningPanel == null) { GameLog.LogWarning(message, this); return; }
        if (lockedTitleText != null) lockedTitleText.text = "بازی دوستانه";
        if (lockedStatusText != null) lockedStatusText.text = message;
        AutoPanelAnimator.OpenPopup(lockedWarningPanel);
        lockedWarningPanel.transform.SetAsLastSibling();
    }

    private void CreateRoom(System.Action<string> publishInvite, System.Action completed)
    {
        if (creatingRoom || joiningRoom)
        { completed?.Invoke(); return; }
        if (TetraServer.IsConnected &&
            TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) <= 0 &&
            TetraServer.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asIntDef(0) >= 5)
        {
            if (goldenPathPanel != null)
            {
                AutoPanelAnimator.OpenPopup(goldenPathPanel);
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
        int request = ++roomEpoch;
        creatingRoom = true;
        if (createButton != null) createButton.interactable = false;
        try
        {
            // The server enforces the free-room quota and premium entitlement.
            int legacyHands = publishInvite != null ? 5 :
                toggle1Hands != null && toggle1Hands.isOn ? 1 :
                toggle3Hands != null && toggle3Hands.isOn ? 3 :
                toggle7Hands != null && toggle7Hands.isOn ? 7 : 5;
            friendlyMatchEntity.RPC(UsesTeamLobby ? "CreateFriendlyRoom" : "GenerateRoomCode", callback =>
            {
                try
                {
                    if (this == null || request != roomEpoch) return;
                    if (!callback.Success)
                    { ShowChatActionNotice("ساخت میز انجام نشد؛ اتصال را بررسی کنید."); return; }
                    var json = JObject.Parse(callback.Value);
                    if (json["success"]?.Value<bool>() != true)
                    {
                        if ((string)json["error"] == "PremiumRequired" && goldenPathPanel != null)
                        { AutoPanelAnimator.OpenPopup(goldenPathPanel); }
                        else ShowChatActionNotice((string)json["error"] == "PremiumRequired"
                            ? "میز رایگان باقی نمانده است؛ اشتراک طلایی لازم است." : "ساخت میز انجام نشد.");
                        return;
                    }
                    string code = (string)json["roomCode"];
                    if (string.IsNullOrEmpty(code))
                    { ShowChatActionNotice("کد میز از سرور دریافت نشد."); return; }
                    AnalyticsManager.Track("friendly_room", new { schema_v = 2, action = "create", host = true, result = "success" });
                    if (publishInvite != null)
                    {
                        // Dispatch to the captured chat before changing the visible screen.
                        try { publishInvite(code); }
                        catch (System.Exception error) { Debug.LogException(error); ShowChatActionNotice("دعوت ارسال نشد. کد میز: " + code); }
                        ChatRoomUI.Instance?.HideForFriendlyRoom();
                        FooterMenu.Instance?.OnHomeClicked();
                        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
                    }
                    if (!UsesTeamLobby) json["isHost"] = true;
                    EnterRoom(json);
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
            }, UsesTeamLobby ? System.Array.Empty<object>() : new object[] { legacyHands });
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

    private readonly UnityEngine.UI.Button[] seatButtons = new UnityEngine.UI.Button[4];
    private readonly TetraServer.Lobby.Member[] seats = new TetraServer.Lobby.Member[4];
    private TetraServer.Lobby lobby;
    private int roomEpoch, revision, selectedSeat = -1, hostSeat = -1, hands = 1;
    private bool joiningRoom, inRoom, ready, editing, starting, reading, readAgain;
    private float nextRead, startDeadline, editDeadline, joinDeadline;
    private int readSequence, editSequence, requestedStartRevision;

    private void OnJoinClicked() => JoinRoom(joinCodeInput.text.Trim());
    private void OnResumeRoomClicked() => JoinRoom(lastActiveRoomCode, true);

    private void JoinRoom(string code, bool resume = false)
    {
        if (joiningRoom || creatingRoom || inRoom || networkManager == null || networkManager.isMatching) return;
        if (string.IsNullOrEmpty(code) || code.Length != 4)
        { ShowChatActionNotice("کد میز باید چهار رقم باشد."); return; }

        InitEntity();
        if (friendlyMatchEntity == null || !TetraServer.IsConnected)
        { ShowChatActionNotice("اتصال به سرور برقرار نیست."); return; }
        joiningRoom = true;
        joinDeadline = Time.unscaledTime + 12f;
        joinButton.interactable = false;
        int request = ++roomEpoch;
        friendlyMatchEntity.RPC(ReadRoomMethod, callback =>
        {
            if (this == null || request != roomEpoch) return;
            joiningRoom = false;
            joinButton.interactable = true;
            if (!callback.Success) { ShowChatActionNotice("ارتباط با میز برقرار نشد."); return; }
            var state = JObject.Parse(callback.Value);
            if ((bool?)state["success"] != true || (bool?)state["started"] == true || (bool?)state["starting"] == true)
            { ShowChatActionNotice("میز در دسترس نیست یا نسخهٔ بازی متفاوت است."); return; }
            if ((bool?)state["full"] == true) { ShowChatActionNotice("میز پر است."); return; }
            if (!UsesTeamLobby)
            {
                state["roomCode"] = code;
                state["isHost"] = resume && isHostActiveRoom;
                if (!resume) friendlyMatchEntity.RPC("SaveActiveRoomCode", code, false);
            }
            EnterRoom(state);
        }, code);
    }

    private double roomEnteredAt = -1;
    private void EnterRoom(JObject state)
    {
        if (!TetraServer.IsConnected || networkManager.isMatching)
        { ShowChatActionNotice("اتصال به میز ممکن نیست. دوباره تلاش کنید."); return; }
        roomEpoch++;
        inRoom = true;
        VoiceChatManager.Instance?.SetFriendlyMode(true);
        roomEnteredAt = Time.realtimeSinceStartupAsDouble;
        AnalyticsManager.Track("friendly_room_entered", new { host = (bool?)state["isHost"] == true });
        lastActiveRoomCode = (string)state["roomCode"];
        roomCodeDisplay.text = lastActiveRoomCode;
        isHostActiveRoom = (bool?)state["isHost"] == true;
        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);
        hands = (int?)state["handsCount"] ?? DefaultHands;
        revision = 0;
        voiceRoom = null;
        SyncHandsUI(hands);
        DrawSeats();
        RefreshControls();
        ShowPanel(lobbyPanel);
        nextRead = Time.unscaledTime + 12f;
        networkManager.StartFriendlyMatchNetwork(lastActiveRoomCode, hands, isHostActiveRoom, OnLobbyUpdated);
    }

    private void BindHands(Toggle toggle, int count)
    {
        if (toggle == null) return;
        toggle.onValueChanged.AddListener(on =>
        {
            if (!on || !CanEdit || hands == count) return;
            if (UsesTeamLobby) EditRoom(count, -1, -1);
            else
            {
                ApplyLegacyHands(count);
                networkManager.SendLobbyMessage("SYNC_HANDS_" + count);
            }
        });
    }

    internal void ApplyLegacyHands(int count)
    {
        if (UsesTeamLobby || !inRoom) return;
        hands = count;
        Hokm.HokmMatchConfig.I.ApplyRules("Friendly", hands, true);
        SyncHandsUI(hands);
    }

    public void SyncHandsUI(int count)
    {
        var toggles = new[] { toggle1Hands, toggle3Hands, toggle5Hands, toggle7Hands };
        for (int i = 0; i < toggles.Length; i++)
            if (toggles[i] != null && count == 2 * i + 1) toggles[i].SetIsOnWithoutNotify(true);
        for (int i = 0; i < toggles.Length; i++)
            if (toggles[i] != null && count != 2 * i + 1) toggles[i].SetIsOnWithoutNotify(false);
    }

    private bool CanEdit => isHostActiveRoom && inRoom && ready && !editing && !starting;

    private void RefreshControls()
    {
        bool canEdit = CanEdit;
        startGameButton.gameObject.SetActive(isHostActiveRoom);
        startGameButton.interactable = canEdit;
        if (voiceSwitch != null)
        {
            bool enabled = !string.IsNullOrEmpty(voiceRoom);
            voiceSwitch.gameObject.SetActive(UsesTeamLobby);
            voiceSwitch.interactable = canEdit;
            voiceTrack.color = enabled ? new Color32(62, 181, 38, 255) : new Color32(109, 94, 90, 255);
            voiceKnob.anchorMin = new Vector2(enabled ? 0.53f : 0.05f, 0.08f);
            voiceKnob.anchorMax = new Vector2(enabled ? 0.95f : 0.47f, 0.92f);
        }
        leaveRoomButton.interactable = !starting;
        if (toggle1Hands != null) toggle1Hands.interactable = canEdit;
        if (toggle3Hands != null) toggle3Hands.interactable = canEdit;
        if (toggle5Hands != null) toggle5Hands.interactable = canEdit;
        if (toggle7Hands != null) toggle7Hands.interactable = canEdit;
        if (swapButtonRight != null)
        {
            swapButtonRight.gameObject.SetActive(UsesTeamLobby && isHostActiveRoom);
            swapButtonRight.interactable = canEdit && (seats[1] != null || seats[2] != null);
        }
        if (swapButtonLeft != null)
        {
            swapButtonLeft.gameObject.SetActive(UsesTeamLobby && isHostActiveRoom);
            swapButtonLeft.interactable = canEdit && (seats[3] != null || seats[2] != null);
        }
        for (int i = 0; i < 4; i++)
        {
            var button = seatButtons[i];
            if (button == null) continue;
            button.interactable = canEdit;
            if (button.targetGraphic != null)
                button.targetGraphic.color = selectedSeat == i ? new Color(1f, 0.79f, 0.35f) : Color.white;
        }
    }

    private void SelectSeat(int seat)
    {
        if (!CanEdit) return;
        if (selectedSeat >= 0 && selectedSeat != seat) { SwapSeats(selectedSeat, seat); return; }
        selectedSeat = selectedSeat == seat ? -1 : seat;
        RefreshControls();
    }

    private void SwapSeats(int a, int b)
    {
        if (!CanEdit) return;
        selectedSeat = -1;
        if (seats[a] == null && seats[b] == null) { RefreshControls(); return; }
        EditRoom(hands, a, b);
    }

    private void ToggleRoomVoice()
    {
        if (!UsesTeamLobby || !CanEdit) return;
        bool enable = string.IsNullOrEmpty(voiceRoom);
        if (enable && TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) <= 0)
        {
            ShowVoicePremium();
            return;
        }
        EditRoom(hands, -1, -1, enable);
    }

    private void ShowVoicePremium()
    {
        if (goldenPathPanel != null) AutoPanelAnimator.OpenPopup(goldenPathPanel);
        else ShowChatActionNotice("برای فعال کردن گفتگوی صوتی اشتراک طلایی لازم است.");
    }

    private void EditRoom(int count, int a, int b, bool? voice = null)
    {
        int request = roomEpoch, sequence = ++editSequence;
        editing = true;
        editDeadline = Time.unscaledTime + 8f;
        selectedSeat = -1;
        RefreshControls();
        void OnEdited(RPCCallBack callback)
        {
            if (this == null || request != roomEpoch || sequence != editSequence) return;
            editing = false;
            var state = callback.Success ? JObject.Parse(callback.Value) : null;
            if (state == null || (bool?)state["success"] != true)
            {
                SyncHandsUI(hands);
                ready = false;
                RefreshControls();
                ReadRoom();
                if ((string)state?["error"] == "PremiumRequired") ShowVoicePremium();
                else ShowChatActionNotice("تنظیمات میز تغییر کرد. دوباره تلاش کنید.");
                return;
            }
            ApplyState(state);
            RefreshControls();
            networkManager.SendLobbyMessage("FRIENDLY_REFRESH");
        }
        if (voice.HasValue)
            friendlyMatchEntity.RPC("SetFriendlyVoice", OnEdited, lastActiveRoomCode, revision, voice.Value);
        else
            friendlyMatchEntity.RPC("EditFriendlyRoom", OnEdited, lastActiveRoomCode, revision, count, a, b);
    }

    public void OnLobbyUpdated(TetraServer.Lobby current)
    {
        if (!inRoom || current == null) return;
        lobby = current;
        if (!UsesTeamLobby)
        {
            System.Array.Clear(seats, 0, seats.Length);
            for (int i = 0; i < current.Members.Count && i < seats.Length; i++)
            {
                var member = current.Members[i];
                int seat = member.InputFlexData == null ? i : member.InputFlexData["Seat"].asIntDef(i);
                seats[seat >= 0 && seat < seats.Length ? seat : i] = member;
            }
            hostSeat = 0;
            ready = true;
            DrawSeats();
            RefreshControls();
        }
        ReadRoom();
    }

    private void Update()
    {
        if (joiningRoom && Time.unscaledTime >= joinDeadline)
        {
            roomEpoch++;
            joiningRoom = false;
            joinButton.interactable = true;
            ShowChatActionNotice("پاسخی از میز دریافت نشد. دوباره تلاش کنید.");
        }
        if (!inRoom || !networkManager.isMatching || TetraServer.HasGameSession) return;
        if (editing && Time.unscaledTime >= editDeadline)
        {
            editSequence++;
            editing = ready = false;
            SyncHandsUI(hands);
            RefreshControls();
            nextRead = 0f;
        }
        if (starting && Time.unscaledTime >= startDeadline)
        {
            networkManager.CancelMatchmaking();
            OnMatchFailed();
            return;
        }
        if ((!UsesTeamLobby && lobby != null) || Time.unscaledTime < nextRead) return;
        if (lobby == null) { OnLeaveClicked(); ShowChatActionNotice("ارتباط با میز برقرار نشد."); return; }
        reading = false;
        ReadRoom();
    }

    private void ReadRoom()
    {
        if (!inRoom || lobby == null || TetraServer.HasGameSession || !networkManager.isMatching) return;
        if (reading) { readAgain = true; return; }
        int request = roomEpoch, sequence = ++readSequence;
        reading = true;
        readAgain = false;
        nextRead = Time.unscaledTime + 8f;
        friendlyMatchEntity.RPC(ReadRoomMethod, callback =>
        {
            if (this == null || request != roomEpoch || sequence != readSequence) return;
            reading = false;
            if (!networkManager.isMatching || TetraServer.HasGameSession) return;
            if (callback.Success)
            {
                var state = JObject.Parse(callback.Value);
                if ((bool?)state["success"] != true)
                {
                    if (!starting) { OnLeaveClicked(); ShowChatActionNotice("میز بسته شد."); }
                    return;
                }
                if (UsesTeamLobby) ApplyState(state);
            }
            if (readAgain) ReadRoom();
        }, lastActiveRoomCode);
    }

    private void ApplyState(JObject state)
    {
        int version = (int?)state["revision"] ?? 0;
        if (version < revision || (string)state["roomCode"] != lastActiveRoomCode) return;
        if (version != revision) selectedSeat = -1;
        revision = version;
        // Only the host's setting. Players join the voice room when the match starts.
        voiceRoom = (string)state["voiceRoom"];
        isHostActiveRoom = (bool?)state["isHost"] == true;
        if ((bool?)state["started"] == true || (bool?)state["starting"] == true)
        {
            if (!starting) { starting = true; startDeadline = Time.unscaledTime + 30f; }
            RefreshControls();
            return;
        }
        if (starting && version > requestedStartRevision)
        {
            starting = false;
            ShowChatActionNotice("ترکیب میز تغییر کرد. پس از بررسی صندلی‌ها دوباره شروع کنید.");
        }

        int count = (int?)state["handsCount"] ?? 1;
        if (count != hands)
        {
            hands = count;
            Hokm.HokmMatchConfig.I.ApplyRules("Friendly", hands, true);
        }
        if (!editing) SyncHandsUI(hands);
        hostSeat = (int?)state["hostSeat"] ?? -1;
        System.Array.Clear(seats, 0, seats.Length);
        int matched = 0;
        bool complete = true;
        for (int i = 0; i < 4; i++)
        {
            string token = (string)state["seat" + i];
            if (string.IsNullOrEmpty(token)) continue;
            seats[i] = lobby.Members.Find(m => m.InputFlexData != null &&
                m.InputFlexData["SeatToken"].asStringDef("") == token);
            if (seats[i] == null) complete = false;
            else matched++;
        }
        ready = complete && matched == lobby.Members.Count && hostSeat >= 0;
        // The match opens inside the host's palace, so have it before the game scene loads.
        if (ready && hostSeat < seats.Length) FriendlyPalaceTable.Preload(seats[hostSeat], lobby.Members);
        DrawSeats();
        RefreshControls();
    }

    private void DrawSeats()
    {
        for (int i = 0; i < 4; i++)
        {
            var slot = playerSlots[i];
            var info = seats[i]?.AccountInfo;
            slot.slotRoot.SetActive(true);
            slot.playerNameText.text = info == null ? "ربات" : info.Nickname ?? "بازیکن";
            slot.playerAvatarImage.sprite = defaultAvatar;
            if (info?.Avatar != null && avatarDatabase != null)
            {
                string key = info.Avatar["Appearance"]["Selected"].asString;
                slot.playerAvatarImage.sprite = avatarDatabase.GetSprite(key) ?? defaultAvatar;
            }
            if (slot.trophyText != null) slot.trophyText.text = "";
            if (slot.xpText != null) slot.xpText.text = "";
            if (slot.hostIcon != null) slot.hostIcon.SetActive(i == hostSeat);
        }
    }

    private void OnStartGameClicked()
    {
        if (!CanEdit) return;
        selectedSeat = -1;
        starting = true;
        requestedStartRevision = revision;
        startDeadline = Time.unscaledTime + 30f;
        nextRead = Time.unscaledTime + 1f;
        RefreshControls();
        if (UsesTeamLobby) networkManager.SendLobbyMessage("START_ROOM_" + revision);
        else
        {
            networkManager.SendLobbyMessage("PLAY_WITH_BOT");
            friendlyMatchEntity.RPC("DestroyRoom", null, lastActiveRoomCode);
        }
    }

    private void OnLeaveClicked()
    {
        if (inRoom && roomEnteredAt >= 0)
            AnalyticsManager.Track("friendly_room", new { schema_v = 2, action = "leave", host = isHostActiveRoom,
                wait = AnalyticsManager.DurationBand(Time.realtimeSinceStartupAsDouble - roomEnteredAt), result = "observed" });
        if (networkManager != null && networkManager.isMatching) networkManager.CancelMatchmaking();
        ClearActiveRoom();
        CloseFriendlyMenu();
    }

    internal bool IsStarting => starting;

    /// <summary>Leaves without closing the room, so the player can return to it from the friendly menu.</summary>
    internal void LeaveRoomOpen()
    {
        ResetRoom();
        AutoPanelAnimator.ClosePopup(lobbyPanel);
    }

    private void ClearActiveRoom()
    {
        InitEntity();
        if (friendlyMatchEntity != null && !string.IsNullOrEmpty(lastActiveRoomCode))
            friendlyMatchEntity.RPC("DestroyRoom", null, lastActiveRoomCode);
        ResetRoom();
    }

    private void OnDestroy()
    {
        if (inRoom && !TetraServer.HasGameSession) VoiceChatManager.Instance?.SetFriendlyMode(false);
    }

    private void ResetRoom()
    {
        roomEnteredAt = -1;
        voiceRoom = null;
        VoiceChatManager.Instance?.SetFriendlyMode(false);
        roomEpoch++;
        joiningRoom = false;
        joinButton.interactable = true;
        inRoom = ready = editing = starting = reading = readAgain = isHostActiveRoom = false;
        lastActiveRoomCode = "";
        selectedSeat = hostSeat = -1;
        lobby = null;
        System.Array.Clear(seats, 0, seats.Length);
        if (resumeRoomPanel != null) resumeRoomPanel.SetActive(false);
        SyncHandsUI(DefaultHands);
        RefreshControls();
    }

    public void OnMatchFailed()
    {
        ResetRoom();
        OpenFriendlyMenu();
        ShowChatActionNotice("شروع بازی انجام نشد. دوباره وارد میز شوید.");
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
            GameLog.LogWarning("خطا در خواندن اطلاعات پریمیوم/میز: " + e.Message);
            freeRoomsCountText.text = "";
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

using Hokm;
using System.Collections;
using System.Collections.Generic;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HokmUIManager : MonoBehaviour
{
    [Header("Friendly Match End Screen")]
    public GameObject[] friendlyMatchHideElements; 
    public GameObject friendlyWinMessageObject;   
    public GameObject friendlyLoseMessageObject;   
    public TextMeshProUGUI friendlyWinText;        
    public TextMeshProUGUI friendlyLoseText;

    [Header("End Game Voice Chat")]
    public MatchVoiceController matchVoiceController;

    [Header("Session Object")]
    public HokmGameSession session;

    [Header("Match Intro")]
    public MatchIntroUI matchIntro;

    [Header("Card System")]
    public CardSpriteData cardSpriteData;
    public CardView cardPrefab;
    public CardDealAnimator dealAnimator;

    [Header("Player Info")]
    public TextMeshProUGUI[] playerNameTexts;
    public TextMeshProUGUI[] playerName_OutlineTexts;
    public TextMeshProUGUI[] playerName_GoldTexts;
    public TextMeshProUGUI[] playerLevelTexts;
    public TextMeshProUGUI[] playerAgeTexts;
    public Image[] playerAvatarImages;
    public AvatarDatabase avatarDatabase;
    public Button[] playerProfileButtons;
    public Transform[] playerProfileGoldPatterns;

    [Header("Game Info")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI phaseText;
    public TextMeshProUGUI trickInfoText;

    [Header("Hand Scores")]
    public TextMeshProUGUI myTeamHandScoreText;
    public TextMeshProUGUI opponentTeamHandScoreText;

    [Header("Trick Indicators")]
    public GameObject[] myTeamTrickDots;
    public GameObject[] opponentTeamTrickDots;

    [Header("Your Turn Indicator")]
    public CanvasGroup yourTurnCanvasGroup;

    [Header("Trump Selection Panel")]
    public GameObject trumpSelectionPanel;
    public Button btnClubs;
    public Button btnDiamonds;
    public Button btnHearts;
    public Button btnSpades;

    [Header("Re-Deal UI")]
    public Button btnReDeal;
    public TextMeshProUGUI reDealCostText;
    public Image reDealCurrencyIcon;
    public Sprite coinSprite;
    public Sprite cashSprite;
    public GameObject warningToastPanel;    
    public TextMeshProUGUI warningToastText;

    [Header("Trump Selection Extras")]
    public GameObject waitingForHakemPanel;
    public TextMeshProUGUI waitingHakemNameText;

    [Header("Bidding Panel")]
    public GameObject bidPanel;
    [Tooltip("In bid order from the lowest bid. Needs enough buttons for the mode with the most bids; extra buttons are hidden.")]
    public Button[] bidButtons;
    public Button btnBidPass;
    public GameObject bidToastPanel;
    public TextMeshProUGUI bidToastNameText;
    public TextMeshProUGUI bidToastMessageText;

    [Header("Shelem Panels")]
    public GameObject shelemBidPanel;
    [Tooltip("In bid order from the lowest bid.")]
    public Button[] shelemBidButtons;
    public Button btnShelemBidPass;
    public GameObject shelemKittyPanel;
    [Tooltip("One button per card of the Hakem's full hand.")]
    public Button[] shelemKittyCardButtons;
    public Button btnShelemKittyConfirm;
    public TextMeshProUGUI shelemKittyTimerText;
    public GameObject shelemKittyWaitingPanel;
    public TextMeshProUGUI shelemKittyWaitingText;
    public GameObject shelemScorePanel;
    public TextMeshProUGUI shelemScoreText;

    [Header("Treasure Panel")]
    public GameObject treasurePanel;
    public TextMeshProUGUI treasureText;

    [Header("Thunder Panel")]
    public GameObject thunderPanel;
    public TextMeshProUGUI thunderText;

    [Header("Crown Animation Center")]
    public Animator crownAnimator;
    public GameObject centerCrownObject;

    [Header("Trump Timer")]
    public Image trumpTimerFillImage;
    public TextMeshProUGUI trumpTimerText;
    public float trumpSelectionTime = 15f;

    [Header("Trump Animator")]
    public TrumpAnimatorController trumpAnimatorController;
    public float delayBeforeTrumpAnimation = 0.3f;

    [Header("Match Over Panels")]
    public GameObject winPanel;
    [SerializeField] internal UnityEngine.Sprite woodenWonChest, silverWonChest, goldenWonChest, magicalWonChest;
    public GameObject losePanel;
    public Button[] backToMenuButtons;
    public string mainMenuSceneName = "Menu";

    [Header("Win/Lose Avatars & Names")]
    public Image[] winPanelWinnerAvatars;
    public Image[] winPanelLoserAvatars;
    public TextMeshProUGUI[] winPanelWinnerNames;
    public TextMeshProUGUI[] winPanelLoserNames;
    public Image[] losePanelWinnerAvatars;
    public Image[] losePanelLoserAvatars;
    public TextMeshProUGUI[] losePanelWinnerNames;
    public TextMeshProUGUI[] losePanelLoserNames;

    [Header("Rewards & Scores")]
    public TextMeshProUGUI winCoinsText;
    public TextMeshProUGUI winXpText;
    public TextMeshProUGUI winTrophyText;
    public TextMeshProUGUI winPanelWinnerScoreText;
    public TextMeshProUGUI winPanelLoserScoreText;
    public TextMeshProUGUI loseXpText;
    public TextMeshProUGUI loseTrophyText;
    public TextMeshProUGUI losePanelWinnerScoreText;
    public TextMeshProUGUI losePanelLoserScoreText;

    [Header("Timer")]
    public TurnTimerUI turnTimerUI;

    [Header("Quick Chat In-Game")]
    public QuickChatDatabase chatDatabase;
    public ChatBubbleUI[] chatBubbles; 

    [Header("Stickers In-Game")]
    public StickerDatabase stickerDatabase; 
    public ChatBubbleUI[] stickerBubbles;

    [Header("Give Up System")]
    public Button btnGiveUp;
    public GameObject giveUpConfirmPanel;
    public Button btnConfirmGiveUp;
    public Button btnCancelGiveUp;

    [Header("Network Status UI")]
    public GameObject reconnectingPanel;

    [Header("Friend System")]
    public Button[] addFriendButtons;
    public GameObject toastMessagePanel;
    public TextMeshProUGUI toastMessageText;

    private TrumpUILogic trumpLogic;
    private MatchResultUILogic matchResultLogic;
    private PlayerProfileUILogic profileLogic;
    private DealAndTurnUILogic dealTurnLogic;
    private SystemAndChatUILogic systemChatLogic;
    private BiddingUILogic biddingLogic;
    private BiddingUILogic shelemBiddingLogic;
    private ShelemKittyUILogic shelemKittyLogic;
    private ShelemScoreUILogic shelemScoreLogic;
    private UpsideUILogic upsideLogic;
    private TreasureUILogic treasureLogic;
    private ThunderUILogic thunderLogic;

    [Header("Friend Request Confirm Panel")]
    public GameObject friendRequestConfirmPanel;
    public Button btnConfirmFriendRequest;
    public Button btnCancelFriendRequest;

    [Header("Incoming Friend Request Panel")]
    public GameObject incomingFriendRequestPanel;
    public TextMeshProUGUI incomingFriendRequestText;
    public Button btnAcceptFriendRequest;
    public Button btnDeclineFriendRequest;

    [Header("Cut Effects")]
    public UIFlipbook[] playerCutEffects;
    public UIFlipbook[] playerCutSmokeEffects;

    [Header("Throwable System")]
    public ThrowableAnimator throwableAnimator;
    public ThrowableDatabase throwableDatabase;

    private void Awake()
    {
        // The controller must run even when the intro root was hidden in the scene.
        // Its Awake hides the visuals; the Idle clip keeps the badge children inactive.
        if (matchIntro != null) matchIntro.gameObject.SetActive(true);
        LeanTween.init(2000);
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    private void Start()
    {
        if (friendRequestConfirmPanel != null) friendRequestConfirmPanel.SetActive(false);
        if (incomingFriendRequestPanel != null) incomingFriendRequestPanel.SetActive(false);

        if (session == null) return;

        trumpLogic = new TrumpUILogic(this, session);
        matchResultLogic = new MatchResultUILogic(this, session);
        profileLogic = new PlayerProfileUILogic(this, session);
        dealTurnLogic = new DealAndTurnUILogic(this, session);
        systemChatLogic = new SystemAndChatUILogic(this, session);
        biddingLogic = new BiddingUILogic(
            this, session, bidPanel, bidButtons, btnBidPass, auction => !(auction is Hokm.ShelemAuction));
        shelemBiddingLogic = new BiddingUILogic(
            this, session, shelemBidPanel, shelemBidButtons, btnShelemBidPass, auction => auction is Hokm.ShelemAuction);
        shelemKittyLogic = new ShelemKittyUILogic(this, session);
        shelemScoreLogic = new ShelemScoreUILogic(this, session);
        upsideLogic = new UpsideUILogic(this, session);
        treasureLogic = new TreasureUILogic(this, session);
        thunderLogic = new ThunderUILogic(this, session);

        upsideLogic.Initialize();
        treasureLogic.Initialize();
        thunderLogic.Initialize();
        biddingLogic.Initialize();
        shelemBiddingLogic.Initialize();
        shelemKittyLogic.Initialize();
        shelemScoreLogic.Initialize();
        trumpLogic.Initialize();
        matchResultLogic.Initialize();
        profileLogic.Initialize();
        dealTurnLogic.Initialize();
        systemChatLogic.Initialize();
        PartnerPeekController.Attach(this);

        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(false);

        if (reconnectingPanel != null)
        {
            // A short internal catch-up should be invisible to the player.
            bool needsReconnectUI = !Tetra.TetraServer.IsConnected;
            reconnectingPanel.SetActive(needsReconnectUI);
        }

        StartCoroutine(WaitAndSetupFriends());
    }

    private float reconnectHideCooldown = 0f;
    private float continuousCatchUpSeconds = 0f;
    private const float CatchUpPanelDelaySeconds = 1.25f;

    // 🟢 متغیر جدید: فرض می‌کنیم در لود اولیه بازی هستیم
    private bool isFirstInitialSync = true;

    private void Update()
    {
        if (reconnectingPanel != null && session != null)
        {
            if (session.IsCatchingUp)
            {
                continuousCatchUpSeconds += Time.unscaledDeltaTime;
            }
            else
            {
                continuousCatchUpSeconds = 0f;
            }

            // ۱. بررسی وضعیت‌های شبکه و سینکِ خود سشن
            bool catchUpNeedsPanel =
                continuousCatchUpSeconds >= CatchUpPanelDelaySeconds;
            bool isNetworkBad =
                !Tetra.TetraServer.IsConnected || catchUpNeedsPanel;

            // ۲. بررسی وضعیت اسم‌ها
            bool areNamesUnsynced = false;
            if (playerNameTexts != null && playerNameTexts.Length > 0 && playerNameTexts[0] != null)
            {
                if (playerNameTexts[0].text == "..." || string.IsNullOrEmpty(playerNameTexts[0].text))
                {
                    areNamesUnsynced = true;
                }
                else
                {
                    // 🟢 به محض اینکه اسم‌ها حتی برای یک فریم سینک شدند، لود اولیه تمام شده است
                    isFirstInitialSync = false;
                }
            }

            // ۳. شرط جدید: پنل رو نشون بده اگه اینترنت خراب بود، 
            // یا (اسم‌ها سه نقطه بودن + لود اولیه بازی هم نبودیم)
            if (isNetworkBad || (areNamesUnsynced && !isFirstInitialSync))
            {
                reconnectHideCooldown = 1.0f;

                if (!reconnectingPanel.activeSelf)
                {
                    reconnectingPanel.SetActive(true);
                }
            }
            else
            {
                // وقتی مشکل حل شد، تایمر کم می‌شود تا پنل بسته شود
                if (reconnectHideCooldown > 0)
                {
                    reconnectHideCooldown -= Time.unscaledDeltaTime;
                    if (reconnectHideCooldown <= 0)
                    {
                        reconnectingPanel.SetActive(false);
                    }
                }
            }
        }
    }

    private void OnDestroy()
    {
        Tetra.Voice.VoiceChatManager.Instance?.SetFriendlyRoom(null);
        trumpLogic?.Dispose();
        matchResultLogic?.Dispose();
        profileLogic?.Dispose();
        dealTurnLogic?.Dispose();
        systemChatLogic?.Dispose();
        biddingLogic?.Dispose();
        shelemBiddingLogic?.Dispose();
        shelemKittyLogic?.Dispose();
        shelemScoreLogic?.Dispose();
        upsideLogic?.Dispose();
        treasureLogic?.Dispose();
        thunderLogic?.Dispose();
    }

    public int ToSeatIndex(int playerIndex) => (playerIndex - session.MyPlayerIndex + 4) % 4;
    public int ToPlayerIndex(int seatIndex) => (seatIndex + session.MyPlayerIndex) % 4;

    public string GetPlayerNickname(int playerIndex)
    {
        string rawName = $"P{playerIndex}";

        if (session.Members != null && playerIndex < session.Members.Count)
        {
            rawName = session.Members[playerIndex].Nickname ?? rawName;
        }
        else if (session.Players != null && playerIndex < session.Players.Length)
        {
            rawName = session.Players[playerIndex].DisplayName ?? rawName;
        }

        bool isFriendlyMatch = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey, "") == "Friendly";

        if (isFriendlyMatch && rawName.ToLower().StartsWith("player"))
        {
            return "ربات";
        }

        return rawName;
    }

    public Sprite GetAvatarSprite(FlexData avatarData)
    {
        if (avatarData == null || avatarDatabase == null) return null;
        string avatarKey = avatarData["Appearance"]["Selected"].asString;
        if (string.IsNullOrEmpty(avatarKey)) avatarKey = "Avatar01";
        return avatarDatabase.GetSprite(avatarKey);
    }

    public Sprite GetPlayerAvatarSprite(int playerIndex)
    {
        if (session.Members != null && playerIndex < session.Members.Count)
            return GetAvatarSprite(session.Members[playerIndex].Avatar);
        return null;
    }

    public string GetPlayerAccountId(int playerIndex)
    {
        if (session.Members != null && playerIndex >= 0 && playerIndex < session.Members.Count)
            return session.Members[playerIndex]?.AccountId;
        return null;
    }

    private IEnumerator WaitAndSetupFriends()
    {
        while (session == null || session.Members == null || session.Members.Count == 0)
        {
            yield return new WaitForSeconds(0.5f);
        }

        yield return new WaitForSeconds(1f);
        SetupFriendButtons();

        if (profileLogic != null)
        {
            profileLogic.UpdateAllPlayersLevels();
        }

        // 🟢 فراخوانی دریافت سن اکانت بازیکنان
        FetchAndSetPlayersAge();
    }

    public void SetupFriendButtons()
    {
        for (int i = 0; i < 4; i++)
        {
            int seatIndex = i;
            int playerIndex = ToPlayerIndex(seatIndex);

            if (addFriendButtons[seatIndex] == null) continue;

            if (playerIndex == session.MyPlayerIndex)
            {
                addFriendButtons[seatIndex].gameObject.SetActive(false);
                continue;
            }

            string accountId = GetPlayerAccountId(playerIndex);
            var friendState = ProfilePanelUI.GetFriendState(accountId);

            if (friendState != Tetra.TetraServer.FriendState.NotRelate)
            {
                addFriendButtons[seatIndex].gameObject.SetActive(false);
            }
            else
            {
                addFriendButtons[seatIndex].gameObject.SetActive(true);
                addFriendButtons[seatIndex].onClick.RemoveAllListeners();
                addFriendButtons[seatIndex].onClick.AddListener(() =>
                {
                    string currentAccountId = GetPlayerAccountId(playerIndex);
                    OnClick_AddFriendInGame(seatIndex, currentAccountId);
                });
            }
        }
    }


    private void OnClick_AddFriendInGame(int seatIndex, string accountId)
    {
        btnConfirmFriendRequest.onClick.RemoveAllListeners();
        btnConfirmFriendRequest.onClick.AddListener(() =>
        {
            friendRequestConfirmPanel.SetActive(false);
            ExecuteSendFriendRequest(seatIndex, accountId);
        });

        btnCancelFriendRequest.onClick.RemoveAllListeners();
        btnCancelFriendRequest.onClick.AddListener(() =>
        {
            friendRequestConfirmPanel.SetActive(false);
        });

        friendRequestConfirmPanel.SetActive(true);
    }

    private void ExecuteSendFriendRequest(int seatIndex, string accountId)
    {
        addFriendButtons[seatIndex].interactable = false;

        if (string.IsNullOrEmpty(accountId))
        {
            addFriendButtons[seatIndex].gameObject.SetActive(false);
            ShowToastMessage("درخواست دوستی با موفقیت ارسال شد");
            return;
        }

        Tetra.TetraServer.Friends.SendFriendRequest(accountId, (result) =>
        {
            if (result.status == Tetra.TetraServer.Friends.Result.Status.Successful)
            {
                addFriendButtons[seatIndex].gameObject.SetActive(false);
                ShowToastMessage("درخواست دوستی با موفقیت ارسال شد");
            }
            else
            {
                addFriendButtons[seatIndex].interactable = true;
                ShowToastMessage("خطا در ارسال درخواست!");
            }
        }, this);
    }

    public void ShowToastMessage(string message)
    {
        if (toastMessagePanel == null || toastMessageText == null) return;

        toastMessageText.text = message;
        toastMessagePanel.SetActive(true);

        LeanTween.cancel(toastMessagePanel);

        LeanTween.delayedCall(toastMessagePanel, 3f, () =>
        {
            if (toastMessagePanel != null)
                toastMessagePanel.SetActive(false);
        });
    }

    public void ShowIncomingFriendRequest(string senderAccountId, string senderName)
    {
        incomingFriendRequestText.text = senderName;

        btnAcceptFriendRequest.onClick.RemoveAllListeners();
        btnAcceptFriendRequest.onClick.AddListener(() =>
        {
            incomingFriendRequestPanel.SetActive(false);
            AcceptFriendRequest(senderAccountId);
        });

        btnDeclineFriendRequest.onClick.RemoveAllListeners();
        btnDeclineFriendRequest.onClick.AddListener(() =>
        {
            incomingFriendRequestPanel.SetActive(false);
            DeclineFriendRequest(senderAccountId);
        });

        incomingFriendRequestPanel.SetActive(true);
    }

    private void AcceptFriendRequest(string senderAccountId)
    {
        Tetra.TetraServer.Friends.AcceptFriendRequest(senderAccountId, (result) =>
        {
            if (result.status == Tetra.TetraServer.Friends.Result.Status.Successful)
            {
                ShowToastMessage("درخواست دوستی قبول شد");
            }
            else
            {
                ShowToastMessage("خطا در قبول درخواست دوستی!");
            }
        }, this);
    }

    private void DeclineFriendRequest(string senderAccountId)
    {
        Tetra.TetraServer.Friends.RejectFriendRequest(senderAccountId, (result) =>
        {
            if (result.status == Tetra.TetraServer.Friends.Result.Status.Successful)
            {
                ShowToastMessage("درخواست دوستی رد شد");
            }
            else
            {
                ShowToastMessage("خطا در رد درخواست دوستی!");
            }
        }, this);
    }

    private void OnEnable()
    {
        if (session != null)
        {
            session.OnThrowableReceived += HandleThrowableReceived;
            session.OnThrowableContentReceived += HandleThrowableContentReceived;
        }
    }

    private void OnDisable()
    {
        if (session != null)
        {
            session.OnThrowableReceived -= HandleThrowableReceived;
            session.OnThrowableContentReceived -= HandleThrowableContentReceived;
        }
    }
    private void HandleIncomingFriendRequest(Tetra.TetraServer.Friends.Friend friend)
    {
        Tetra.TetraServer.Friends.GetInBoxFriendRequests((result) =>
        {
            if (result != null && result.Items != null && result.Items.Count > 0)
            {
                string senderAccountId = result.Items[0].Info.AccountId;
                string senderName = result.Items[0].Info.Nickname;

                if (session != null && session.Members != null)
                {
                    for (int i = 0; i < session.Members.Count; i++)
                    {
                        if (session.Members[i].AccountId == senderAccountId)
                        {
                            if (!string.IsNullOrEmpty(session.Members[i].Nickname))
                            {
                                senderName = session.Members[i].Nickname;
                            }
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(senderName))
                {
                    senderName = "یک بازیکن";
                }

                ShowIncomingFriendRequest(senderAccountId, senderName);
            }
        }, 1, 10, this);
    }

    private void HandleThrowableReceived(int senderPlayerIndex, int targetPlayerIndex, string itemId)
    {
        PlayThrowable(senderPlayerIndex, targetPlayerIndex, itemId, null);
    }

    private void HandleThrowableContentReceived(HokmGameSession.ThrowableContentEvent data)
    {
        PlayThrowable(data.senderIndex, data.targetIndex, data.itemId, data.contentId);
    }

    private void PlayThrowable(int senderPlayerIndex, int targetPlayerIndex, string itemId, string contentId)
    {
        if (throwableAnimator == null || throwableDatabase == null) return;

        int senderSeat = ToSeatIndex(senderPlayerIndex);
        int targetSeat = ToSeatIndex(targetPlayerIndex);

        var itemData = throwableDatabase.GetItem(itemId);

        if (itemData != null && itemData.flyPrefab != null)
        {
            throwableAnimator.PlayThrowAnimation(senderSeat, targetSeat, itemData, () =>
            {
                GameLog.Log($"Item {itemId} hit the target!");
            }, contentId);
        }
    }

    public void PlayCutEffectForPlayer(int serverPlayerIndex)
    {
        int seatIndex = ToSeatIndex(serverPlayerIndex);

        if (playerCutEffects != null && seatIndex >= 0 && seatIndex < playerCutEffects.Length)
        {
            if (playerCutEffects[seatIndex] != null && playerCutSmokeEffects[seatIndex] != null)
            {
                playerCutEffects[seatIndex].gameObject.SetActive(true);
                playerCutSmokeEffects[seatIndex].gameObject.SetActive(true);
                playerCutEffects[seatIndex].PlayFromStart();
                playerCutSmokeEffects[seatIndex].PlayFromStart();
            }
        }
    }

    private string GetFormattedAgeText(int totalDays)
    {
        if (totalDays < 365)
        {
            int months = Mathf.RoundToInt(totalDays / 30f);

            if (months < 1)
            {
                months = 1;
            }

            if (months >= 12)
            {
                return "1 سال";
            }

            return $"{months} ماه";
        }
        else
        {
            int years = Mathf.RoundToInt(totalDays / 365f);

            return $"{years} سال";
        }
    }

    public void FetchAndSetPlayersAge()
    {
        for (int i = 0; i < 4; i++)
        {
            int seatIndex = i;
            int playerIndex = ToPlayerIndex(seatIndex);

            var ageText = playerAgeTexts != null && seatIndex < playerAgeTexts.Length
                ? playerAgeTexts[seatIndex] : null;
            var levelText = ProgressManager.UsesAccountProgression &&
                playerLevelTexts != null && seatIndex < playerLevelTexts.Length
                ? playerLevelTexts[seatIndex] : null;
            if (ageText == null && levelText == null) continue;

            string accountId = GetPlayerAccountId(playerIndex);

            if (string.IsNullOrEmpty(accountId))
            {
                if (ageText != null)
                {
                    ageText.text = "";
                    SetPlayerGoldenStatus(seatIndex, false);
                }
                continue;
            }

            if (ageText != null)
            {
                ageText.text = "...";
                SetPlayerGoldenStatus(seatIndex, false);
            }

            FetchGameplayProfile(accountId, (networkData) =>
            {
                if (this == null || accountId != GetPlayerAccountId(ToPlayerIndex(seatIndex))) return;

                FlexData profileFlex = networkData?["user"]["profile"];
                if (profileFlex != null && levelText != null &&
                    ProfileManager.GetRemoteLevel(profileFlex) is int level)
                    levelText.text = level.ToString();

                if (ageText != null)
                {
                    if (profileFlex != null)
                    {
                        int dayOld = networkData["user"]["day_old"].asIntDef(1);
                        ageText.text = GetFormattedAgeText(dayOld);

                        bool isPremium = profileFlex["GoldenPath"]["IsPremium"].asIntDef(0) == 1;

                        SetPlayerGoldenStatus(seatIndex, isPremium);
                    }
                    else
                    {
                        ageText.text = "";
                        SetPlayerGoldenStatus(seatIndex, false);
                    }
                }
            });
        }
    }

    private void FetchGameplayProfile(string accountId, System.Action<FlexData> onComplete)
    {
        if (matchIntro != null) matchIntro.FetchPlayerProfile(accountId, onComplete);
        else ProfileManager.FetchUserProfileNetwork(accountId, onComplete);
    }

    public void ShowBidToast(string playerName, string message)
    {
        if (bidToastPanel == null || bidToastNameText == null || bidToastMessageText == null) return;

        bidToastNameText.text = playerName;
        bidToastMessageText.text = message;
        bidToastPanel.SetActive(true);

        LeanTween.cancel(bidToastPanel);
        LeanTween.delayedCall(bidToastPanel, 3f, () =>
        {
            if (bidToastPanel != null) bidToastPanel.SetActive(false);
        });
    }

    public void ShowWarningToast(string message)
    {
        if (warningToastPanel == null || warningToastText == null) return;

        warningToastText.text = message;
        warningToastPanel.SetActive(true);

        LeanTween.cancel(warningToastPanel);

        LeanTween.delayedCall(warningToastPanel, 2f, () =>
        {
            if (warningToastPanel != null)
                warningToastPanel.SetActive(false);
        });
    }

    private void SetPlayerGoldenStatus(int seatIndex, bool isPremium)
    {
        if (playerNameTexts != null && playerName_GoldTexts != null && seatIndex < playerNameTexts.Length && playerNameTexts[seatIndex] != null)
        {
            playerName_OutlineTexts[seatIndex].gameObject.SetActive(isPremium);
            playerName_GoldTexts[seatIndex].gameObject.SetActive(isPremium);
            playerNameTexts[seatIndex].gameObject.SetActive(!isPremium);
        }

        if (playerProfileGoldPatterns != null && playerProfileGoldPatterns[seatIndex] != null)
        {
            playerProfileGoldPatterns[seatIndex].gameObject.SetActive(isPremium);
        }
    }
}

using Hokm;
using System.Collections.Generic;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HokmUIManager : MonoBehaviour
{
    [Header("Session Object")]
    public HokmGameSession session;

    [Header("Card System")]
    public CardSpriteData cardSpriteData;
    public CardView cardPrefab;
    public CardDealAnimator dealAnimator;

    [Header("Player Info")]
    public TextMeshProUGUI[] playerNameTexts;
    public Image[] playerAvatarImages;
    public AvatarDatabase avatarDatabase;
    public Button[] playerProfileButtons;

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

    [Header("Trump Selection Extras")]
    public GameObject waitingForHakemPanel;
    public TextMeshProUGUI waitingHakemNameText;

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
    public GameObject losePanel;
    public Button[] backToMenuButtons;
    public string mainMenuSceneName = "MainMenu";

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

    [Header("Give Up System")]
    public Button btnGiveUp;
    public GameObject giveUpConfirmPanel;
    public Button btnConfirmGiveUp;
    public Button btnCancelGiveUp;

    [Header("Network Status UI")]
    public GameObject reconnectingPanel;

    // ══ کلاس‌های لاجیک مستقل ══
    private TrumpUILogic trumpLogic;
    private MatchResultUILogic matchResultLogic;
    private PlayerProfileUILogic profileLogic;
    private DealAndTurnUILogic dealTurnLogic;
    private SystemAndChatUILogic systemChatLogic;

    private void Awake()
    {
        // 🟢 افزایش ظرفیت LeanTween برای جلوگیری از خطای Out of tween spaces در زمان ریکانکت
        LeanTween.init(2000);
    }
    private void Start()
    {
        if (session == null) return;

        // ساخت و مقداردهی لاجیک‌ها
        trumpLogic = new TrumpUILogic(this, session);
        matchResultLogic = new MatchResultUILogic(this, session);
        profileLogic = new PlayerProfileUILogic(this, session);
        dealTurnLogic = new DealAndTurnUILogic(this, session);
        systemChatLogic = new SystemAndChatUILogic(this, session);

        trumpLogic.Initialize();
        matchResultLogic.Initialize();
        profileLogic.Initialize();
        dealTurnLogic.Initialize();
        systemChatLogic.Initialize();

        // وضعیت‌های اولیه
        if (trumpSelectionPanel != null) trumpSelectionPanel.SetActive(false);
        if (waitingForHakemPanel != null) waitingForHakemPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (giveUpConfirmPanel != null) giveUpConfirmPanel.SetActive(false);

        // 🟢 مدیریت پنل برای ورود جدید به بازی نیمه‌کاره
        if (reconnectingPanel != null)
        {
            // اگر از لاگین‌منیجر مستقیماً به خاطر سشن فعال به اینجا آمده‌ایم و بازی در حال فست‌فوروارد است، پنل روشن بماند.
            // اگر یک بازی عادی و جدید را استارت زده‌ایم، پنل همینجا خاموش شود.
            reconnectingPanel.SetActive(session.IsCatchingUp);
        }
    }

    private void OnDestroy()
    {
        trumpLogic?.Dispose();
        matchResultLogic?.Dispose();
        profileLogic?.Dispose();
        dealTurnLogic?.Dispose();
        systemChatLogic?.Dispose();
    }

    // ─── Helpers (مورد استفاده بقیه کلاس‌ها) ───
    public int ToSeatIndex(int playerIndex) => (playerIndex - session.MyPlayerIndex + 4) % 4;
    public int ToPlayerIndex(int seatIndex) => (seatIndex + session.MyPlayerIndex) % 4;

    public string GetPlayerNickname(int playerIndex)
    {
        if (session.Members != null && playerIndex < session.Members.Count)
            return session.Members[playerIndex].Nickname ?? $"P{playerIndex}";
        return (session.Players != null && playerIndex < session.Players.Length)
            ? session.Players[playerIndex].DisplayName : $"P{playerIndex}";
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
}
using System;
using System.Collections.Generic;
using Tetra;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster))]
public sealed class MatchIntroUI : MonoBehaviour
{
    [Serializable]
    public sealed class BadgeView
    {
        [Header("Player Name")]
        [Tooltip("Keep the three name objects as siblings so hiding Player Name cannot hide the gold texts.")]
        public TMP_Text playerName;
        public TMP_Text goldName;
        public TMP_Text nameOutline;

        [Header("Player Appearance")]
        public Image avatar;
        public TMP_Text level;
        [Tooltip("Default ribbon overlay shown for every player.")]
        public GameObject goldLayer;

        public void SetName(string value)
        {
            if (playerName != null) playerName.text = value;
            if (goldName != null) goldName.text = value;
            if (nameOutline != null) nameOutline.text = value;
        }

        public void SetPremium(bool isPremium)
        {
            // Until both optional gold texts are attached, keep the normal name readable.
            bool showGoldName = isPremium && goldName != null && nameOutline != null;
            if (playerName != null) playerName.gameObject.SetActive(!showGoldName);
            if (goldName != null) goldName.gameObject.SetActive(showGoldName);
            if (nameOutline != null) nameOutline.gameObject.SetActive(showGoldName);
        }

        public void WarmUpText()
        {
            // Build glyphs and meshes while the intro is still hidden, including optional gold names.
            if (playerName != null) playerName.ForceMeshUpdate(true);
            if (goldName != null) goldName.ForceMeshUpdate(true);
            if (nameOutline != null) nameOutline.ForceMeshUpdate(true);
            if (level != null) level.ForceMeshUpdate(true);
        }
    }

    [Header("Scene References")]
    [SerializeField] private HokmGameSession session;
    [SerializeField] private HokmUIManager ui;
    [SerializeField] private Animator introAnimator;
    [SerializeField] private AnimationClip introClip;

    [Header("Intro Audio")]
    [SerializeField] private AudioSource introAudioSource;
    [SerializeField] private AudioClip gameplayIntroSFX;

    [Header("Your Team")]
    [SerializeField] private BadgeView myBadge = new BadgeView();
    [SerializeField] private BadgeView teammateBadge = new BadgeView();

    [Header("Opponents")]
    [SerializeField] private BadgeView opponentFirstBadge = new BadgeView();
    [SerializeField] private BadgeView opponentSecondBadge = new BadgeView();

    private static readonly int IntroState = Animator.StringToHash("Base Layer.GamePlay_IntroBadges");
    private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    private readonly Dictionary<string, FlexData> profiles = new Dictionary<string, FlexData>();
    private readonly Dictionary<string, Action<FlexData>> pendingProfiles =
        new Dictionary<string, Action<FlexData>>();
    private CanvasGroup visibility;
    private bool showing;
    private bool populated;
    private bool introAudioPlayed;

    private void Awake()
    {
        visibility = GetComponent<CanvasGroup>();
        visibility.alpha = 0f;
        visibility.interactable = false;
        visibility.blocksRaycasts = false;

        if (introAudioSource != null)
        {
            introAudioSource.playOnAwake = false;
            introAudioSource.loop = false;
            introAudioSource.Stop();
            if (gameplayIntroSFX != null) introAudioSource.clip = gameplayIntroSFX;
            // Decode before the shared ready barrier, not on the first animated frame.
            if (introAudioSource.clip != null) introAudioSource.clip.LoadAudioData();
        }

        if (introAnimator == null) introAnimator = GetComponent<Animator>();
        if (introAnimator != null)
        {
            introAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            SampleIdle();
        }

        if (introClip != null &&
            Mathf.Abs(introClip.length - HokmGameSession.MatchIntroAnimationSeconds) > 0.02f)
            Debug.LogWarning("[MatchIntro] Clip length differs from the shared session intro duration.", this);
    }

    private void LateUpdate()
    {
        if (session == null || ui == null || introAnimator == null ||
            !session.HasMatchIntro || !session.IsMatchIntroPending ||
            session.IsLoading || session.IsCatchingUp || session.MyPlayerIndex < 0 ||
            (session.HasMatchIntroStarted &&
             session.MatchIntroElapsed >= HokmGameSession.MatchIntroAnimationSeconds))
        {
            Hide();
            return;
        }

        if (!populated)
        {
            populated = true;
            BindBadge(myBadge, 0);
            BindBadge(teammateBadge, 2);
            BindBadge(opponentFirstBadge, 1);
            BindBadge(opponentSecondBadge, 3);
            myBadge?.WarmUpText();
            teammateBadge?.WarmUpText();
            opponentFirstBadge?.WarmUpText();
            opponentSecondBadge?.WarmUpText();
        }

        if (!session.HasMatchIntroStarted)
        {
            Hide();
            return;
        }

        if (!showing)
        {
            // Seek once on entry/reconnect, then let Unity interpolate every render frame.
            // Replaying the state every frame quantizes motion to the SDK's 50 Hz clock.
            float clipSeconds = introClip != null && introClip.length > 0f
                ? introClip.length : HokmGameSession.MatchIntroAnimationSeconds;
            introAnimator.speed = 1f;
            introAnimator.Play(IntroState, 0, Mathf.Clamp01(session.MatchIntroElapsed / clipSeconds));
            introAnimator.Update(0f);
            PlayIntroAudio(session.MatchIntroElapsed);
        }
        visibility.alpha = 1f;
        visibility.blocksRaycasts = true;
        showing = true;
    }

    private void PlayIntroAudio(float elapsed)
    {
        if (introAudioPlayed) return;
        introAudioPlayed = true;

        if (introAudioSource == null || !introAudioSource.isActiveAndEnabled ||
            introAudioSource.clip == null || elapsed >= introAudioSource.clip.length ||
            (HokmAudioManager.Instance != null && HokmAudioManager.Instance.IsSFXMuted))
            return;

        // A late entry uses the same offset as the animation; catch-up never replays the sound.
        introAudioSource.time = Mathf.Max(0f, elapsed);
        introAudioSource.Play();
    }

    private void BindBadge(BadgeView badge, int seatIndex)
    {
        if (badge == null) return;
        int playerIndex = ui.ToPlayerIndex(seatIndex);
        if (session.Members == null || playerIndex < 0 || playerIndex >= session.Members.Count) return;

        SessionMember member = session.Members[playerIndex];
        badge.SetName(ui.GetPlayerNickname(playerIndex));
        if (badge.goldLayer != null) badge.goldLayer.SetActive(true);
        if (badge.avatar != null) badge.avatar.sprite = ui.GetPlayerAvatarSprite(playerIndex);
        if (badge.level != null) badge.level.text = "—";
        ApplyProfile(badge, member.Avatar);

        if (member.Type != MemberType.Player || string.IsNullOrEmpty(member.AccountId)) return;

        if (playerIndex == session.MyPlayerIndex)
            ApplyProfile(badge, TetraServer.ProfileFlexData);

        string accountId = member.AccountId;
        FetchPlayerProfile(accountId, response =>
        {
            if (this == null || session == null || session.Members == null ||
                playerIndex >= session.Members.Count || session.Members[playerIndex].AccountId != accountId)
                return;

            FlexData profile = response?["user"]["profile"];
            if (profile != null) ApplyProfile(badge, profile);
        });
    }

    private static void ApplyProfile(BadgeView badge, FlexData profile)
    {
        if (badge.level != null && ProfileManager.GetRemoteLevel(profile) is int level)
            badge.level.text = level.ToString();
        badge.SetPremium(profile?["GoldenPath"]["IsPremium"].asIntDef(0) == 1);
    }

    // The existing table UI shares these requests instead of fetching the same profiles twice.
    public void FetchPlayerProfile(string accountId, Action<FlexData> onComplete)
    {
        if (string.IsNullOrEmpty(accountId))
        {
            onComplete?.Invoke(null);
            return;
        }

        if (profiles.TryGetValue(accountId, out FlexData cached))
        {
            onComplete?.Invoke(cached);
            return;
        }

        if (pendingProfiles.TryGetValue(accountId, out Action<FlexData> pending))
        {
            pendingProfiles[accountId] = pending + onComplete;
            return;
        }

        pendingProfiles[accountId] = onComplete;
        ProfileManager.FetchUserProfileNetwork(accountId, response =>
        {
            if (this == null) return;
            if (response != null) profiles[accountId] = response;
            if (!pendingProfiles.TryGetValue(accountId, out Action<FlexData> callbacks)) return;
            pendingProfiles.Remove(accountId);
            callbacks?.Invoke(response);
        });
    }

    private void SampleIdle()
    {
        if (introAnimator == null || !introAnimator.isActiveAndEnabled) return;
        introAnimator.speed = 0f;
        introAnimator.Play(IdleState, 0, 0f);
        introAnimator.Update(0f);
    }

    private void Hide()
    {
        if (visibility != null)
        {
            visibility.alpha = 0f;
            visibility.blocksRaycasts = false;
        }

        if (!showing) return;
        showing = false;
        SampleIdle();
    }

    private void OnDisable()
    {
        Hide();
        if (introAudioSource != null) introAudioSource.Stop();
    }
}

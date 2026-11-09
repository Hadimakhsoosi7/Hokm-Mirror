using System.Collections;
using System.Collections.Generic;
using Hokm;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2D table of the Liars mode. Hands, dealing and thrown cards use Hokm's CardDealAnimator,
/// so cards fan, lift, drag and fly exactly like in Hokm. Cards are thrown face down; on a
/// challenge the last play flips over. Built by Tools > Liars > Build UI. All animation uses
/// LeanTween and is skipped while the session replays after a reconnect.
/// </summary>
public class LiarsTableUI : MonoBehaviour
{
    [System.Serializable]
    public class SeatWidgets
    {
        [Tooltip("Placed over this seat's avatar.")]
        public RectTransform root;
        public Image gunImage;
        public TMP_Text chanceText;
        public TMP_Text cardCountText;
        [Tooltip("Shown on the avatar when this player is dead, e.g. a bullet hole.")]
        public GameObject deadOverlay;
        [Tooltip("Your own seat mutes your mic; another seat stops hearing that player.")]
        public Button muteButton;
        public Image muteIcon;
        [Tooltip("Shown while this player is talking.")]
        public GameObject speakingIndicator;
    }

    [Header("Scene")]
    public HokmUIManager ui;
    public GameObject root;
    [Tooltip("Hokm objects hidden in this mode: trick dots, team scores, ...")]
    public GameObject[] hideInLiarsMode;

    [Header("Table")]
    public Image targetCardImage;
    public TMP_Text targetText;
    public RectTransform pileArea;
    [Tooltip("Face-down pile of the cards played earlier in this round.")]
    public Image pileImage;
    public TMP_Text pileCountText;
    public TMP_Text claimText;
    public TMP_Text messageText;
    public GameObject ghostBanner;

    [Header("Buttons")]
    public Button playButton;
    public Button liarButton;

    [Header("Seats (0 = you, then counter-clockwise like HokmUIManager)")]
    public SeatWidgets[] seats = new SeatWidgets[4];

    [Header("Shot")]
    public GameObject shotOverlay;
    public Image shotGunImage;
    public TMP_Text shotText;
    public Image shotFlash;

    [Header("Card Sprites (empty = the current card skin)")]
    public Sprite kingSprite;
    public Sprite queenSprite;
    public Sprite aceSprite;
    [Tooltip("Empty = the skin's Jack.")]
    public Sprite jokerSprite;
    [Tooltip("Empty = the skin's Two of Spades.")]
    public Sprite devilSprite;
    public Sprite cardBackSprite;

    [Header("Sounds")]
    public AudioClip tableSlamClip;
    public AudioClip revolverSpinClip;
    public AudioClip dryFireClip;
    public AudioClip gunshotClip;

    [Header("Voice")]
    public Sprite voiceOnSprite;
    public Sprite voiceOffSprite;

    [Header("Layout")]
    [Tooltip("Gap between cards thrown together, in canvas units.")]
    public float thrownCardSpacing = 45f;

    private HokmGameSession session;
    private LiarsVoice voice;
    private bool modeApplied;
    private bool requestPending;
    private bool dealing;
    private bool? lastCanPlay;
    private readonly List<int> selectionOrder = new List<int>();
    private readonly List<CardView> lastPlayViews = new List<CardView>();
    private readonly HashSet<CardInteraction> hookedInteractions = new HashSet<CardInteraction>();

    private CardDealAnimator DealAnimator => ui != null ? ui.dealAnimator : null;
    private int Me => session.MyPlayerIndex;

    private static readonly Color PlaceholderColor = new Color(0.25f, 0.18f, 0.12f);

    // Three flipped cards finish turning after about one second.
    private const float VerdictDelay = 1.1f;
    private const float GhostBannerSeconds = 3f;

    private void Start()
    {
        if (root != null) root.SetActive(false);
        if (shotOverlay != null) shotOverlay.SetActive(false);

        session = ui != null ? ui.session : FindFirstObjectByType<HokmGameSession>();
        if (session == null) return;

        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnTurnChanged += HandleTurnChanged;
        session.OnLiarsRoundStarted += HandleRoundStarted;
        session.OnLiarsCardsPlayed += HandleCardsPlayed;
        session.OnLiarsShowdown += HandleShowdown;
        session.OnLiarsShot += HandleShot;
        session.OnCatchupCompletedEvent += HandleCatchupCompleted;

        if (playButton != null)
        {
            playButton.onClick.AddListener(OnPlayClicked);
            TMP_Text label = playButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "پرتاب کارت";
        }

        if (liarButton != null) liarButton.onClick.AddListener(OnLiarClicked);

        TMP_Text ghostLabel = ghostBanner != null ? ghostBanner.GetComponent<TMP_Text>() : null;
        if (ghostLabel != null) ghostLabel.text = "حذف شدی";
    }

    private void Update()
    {
        // Hokm code also writes the shared card gate (turn advance, catch-up end), so the
        // Liars gate is re-applied every frame; hands are only rebuilt when it changes.
        if (!modeApplied) return;

        SyncHand(false);
        voice.Tick();
    }

    private void OnDestroy()
    {
        if (modeApplied)
        {
            CardView.FaceSpriteOverride = null;
            CardInteraction.MultiSelect = false;
            voice.Stop();
        }

        if (session == null) return;

        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnTurnChanged -= HandleTurnChanged;
        session.OnLiarsRoundStarted -= HandleRoundStarted;
        session.OnLiarsCardsPlayed -= HandleCardsPlayed;
        session.OnLiarsShowdown -= HandleShowdown;
        session.OnLiarsShot -= HandleShot;
        session.OnCatchupCompletedEvent -= HandleCatchupCompleted;
    }

    // ══ Session Events ══

    private bool ApplyMode()
    {
        if (session == null || !session.IsLiarsMode) return false;
        if (modeApplied) return true;

        modeApplied = true;
        if (root != null) root.SetActive(true);
        if (hideInLiarsMode != null)
        {
            foreach (GameObject item in hideInLiarsMode)
            {
                if (item != null) item.SetActive(false);
            }
        }

        // Hokm's card views draw Liars faces, and several cards can be lifted at once.
        CardView.FaceSpriteOverride = ResolveFace;
        CardInteraction.MultiSelect = true;
        voice = new LiarsVoice(session, ui, seats, voiceOnSprite, voiceOffSprite);
        return true;
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (!ApplyMode()) return;
        if (phase == GamePhase.MatchOver)
        {
            if (shotOverlay != null) shotOverlay.SetActive(false);
            voice.Stop();

            // The result screen takes over; nothing of the table may show through it.
            StopAllCoroutines();
            if (root != null) root.SetActive(false);
            if (DealAnimator != null) DealAnimator.ClearAll();
        }

        SyncHand(false);
    }

    private void HandleTurnChanged(int playerIndex)
    {
        if (!ApplyMode()) return;
        requestPending = false;
        RefreshInfo();
        SyncHand(true);
    }

    private void HandleCatchupCompleted()
    {
        if (!ApplyMode()) return;
        RefreshPlayerIdentities();
        AimSeatGuns();
        RebuildTable();
        voice.TryStart();
    }

    private void HandleRoundStarted()
    {
        if (!ApplyMode()) return;

        selectionOrder.Clear();
        requestPending = false;
        if (claimText != null) claimText.text = string.Empty;
        if (messageText != null) messageText.text = string.Empty;
        RefreshPlayerIdentities();
        AimSeatGuns();
        RefreshInfo();

        if (session.IsCatchingUp) return;

        voice.TryStart();

        if (targetCardImage != null)
        {
            targetCardImage.transform.localScale = Vector3.zero;
            LeanTween.scale(targetCardImage.gameObject, Vector3.one, 0.4f).setEase(LeanTweenType.easeOutBack);
        }

        StopAllCoroutines();
        StartCoroutine(DealRound());
    }

    private void HandleCardsPlayed(int playerIndex, int count)
    {
        if (!ApplyMode()) return;

        if (claimText != null)
        {
            claimText.text = $"{count} {TypeName(session.Liars.Target)}";
        }

        if (session.IsCatchingUp || DealAnimator == null)
        {
            RefreshInfo();
            return;
        }

        // A play that arrives during the deal animation: show the final state at once.
        if (dealing)
        {
            RebuildTable();
            return;
        }

        if (playerIndex == Me) selectionOrder.Clear();

        // The previous play goes onto the face-down pile, then the new cards are thrown.
        CollectLastPlayToPile();
        ThrowLastPlay(false);

        RefreshInfo();
        SyncHand(true);
    }

    private void HandleShowdown(LiarsShowdown result)
    {
        if (!ApplyMode()) return;

        RefreshButtons();

        if (!session.IsCatchingUp)
        {
            ShowMessage(result.Forced ? "دوئل!" : "دروغگو!");
            HokmAudioManager.Instance?.PlayCustomSound(tableSlamClip);

            string verdict = result.DevilTriggered ? "کارت شیطان!" : result.WasLie ? "دروغ بود!" : "راست بود!";
            StartCoroutine(ShowMessageAfter(VerdictDelay, verdict));
        }

        RevealLastPlay(session.IsCatchingUp);
    }

    private IEnumerator ShowMessageAfter(float delay, string message)
    {
        yield return new WaitForSeconds(delay);
        ShowMessage(message);
    }

    private void HandleShot(LiarsShot shot)
    {
        if (!ApplyMode()) return;

        if (session.IsCatchingUp || shotOverlay == null)
        {
            RefreshSeats();
            return;
        }

        shotOverlay.SetActive(true);
        HokmAudioManager.Instance?.PlayCustomSound(revolverSpinClip);
        GameObject gun = shotGunImage != null ? shotGunImage.gameObject : shotOverlay;
        LeanTween.cancel(gun);
        gun.transform.position = SeatPosition(shot.PlayerIndex);
        gun.transform.localScale = Vector3.zero;
        gun.transform.localRotation = Quaternion.identity;

        var facing = new Vector3(GunFacing(gun.transform.position, ui.ToSeatIndex(shot.PlayerIndex)), 1f, 1f);
        if (shotText != null)
        {
            // The text is a child of the gun, so it cancels the gun's mirroring.
            shotText.transform.localScale = facing;
            shotText.text = "…";
        }

        if (shotFlash != null) shotFlash.gameObject.SetActive(false);

        LeanTween.scale(gun, facing, 0.3f).setEase(LeanTweenType.easeOutBack);
        LeanTween.rotateZ(gun, 15f, 0.12f).setDelay(0.4f).setLoopPingPong(3);

        LeanTween.delayedCall(gun, 1.2f, () =>
        {
            if (shotText != null) shotText.text = shot.Died ? "بنگ!" : "تق!";
            HokmAudioManager.Instance?.PlayCustomSound(shot.Died ? gunshotClip : dryFireClip);
            if (shot.Died && shot.PlayerIndex == Me) ShowGhostBannerOnce();

            if (shot.Died && shotFlash != null)
            {
                shotFlash.gameObject.SetActive(true);
                shotFlash.color = new Color(1f, 1f, 1f, 0.85f);
                LeanTween.value(shotFlash.gameObject, a => shotFlash.color = new Color(1f, 1f, 1f, a), 0.85f, 0f, 0.5f)
                    .setOnComplete(() => shotFlash.gameObject.SetActive(false));
                LeanTween.rotateZ(gun, 35f, 0.1f).setLoopPingPong(1);
            }

            RefreshSeats();
            SeatWidgets widgets = GetSeatWidgets(shot.PlayerIndex);
            if (shot.Died && widgets != null && widgets.deadOverlay != null)
            {
                widgets.deadOverlay.transform.localScale = Vector3.one * 2f;
                LeanTween.scale(widgets.deadOverlay, Vector3.one, 0.35f).setEase(LeanTweenType.easeOutBounce);
            }

            LeanTween.scale(gun, Vector3.zero, 0.25f).setDelay(0.8f)
                .setOnComplete(() => shotOverlay.SetActive(false));
        });
    }

    private void ShowGhostBannerOnce()
    {
        if (ghostBanner == null) return;

        ghostBanner.SetActive(true);
        LeanTween.cancel(ghostBanner);
        LeanTween.delayedCall(ghostBanner, GhostBannerSeconds, () =>
        {
            if (ghostBanner != null) ghostBanner.SetActive(false);
        });
    }

    // ══ Cards On The Table ══

    private IEnumerator DealRound()
    {
        CardDealAnimator animator = DealAnimator;
        if (animator == null || Me < 0) yield break;

        dealing = true;

        // The revealed cards of the last round fly back to the deck first.
        if (lastPlayViews.Count > 0 && pileImage != null)
        {
            animator.CollectCardsToPoint(pileImage.transform.position, null, 0f, false);
            yield return new WaitForSeconds(0.6f);
        }

        ResetTable();

        LiarsGame game = session.Liars;
        int first = game.CurrentTurn >= 0 ? game.CurrentTurn : 0;
        bool dealtAny = false;
        for (int offset = 0; offset < LiarsGame.PlayerCount; offset++)
        {
            int player = (first + offset) % LiarsGame.PlayerCount;
            IReadOnlyList<int> hand = game.GetHand(player);
            if (hand.Count == 0) continue;

            if (dealtAny) yield return new WaitForSeconds(HokmGameSession.LiarsDealGapSeconds);
            dealtAny = true;

            yield return animator.DealCardsToPlayer(player, ToCards(hand), ShowFace(player), false);
        }

        animator.FinishDeal();
        dealing = false;
        SyncHand(true);
    }

    /// <summary>Shows the current state at once: hands, the last play on its slot and the pile.</summary>
    private void RebuildTable()
    {
        StopAllCoroutines();
        dealing = false;
        ResetTable();

        CardDealAnimator animator = DealAnimator;
        LiarsGame game = session.Liars;
        if (animator != null && Me >= 0 && game.Phase != LiarsPhase.NotStarted && session.CurrentPhase != GamePhase.MatchOver)
        {
            for (int player = 0; player < LiarsGame.PlayerCount; player++)
            {
                IReadOnlyList<int> hand = game.GetHand(player);
                if (hand.Count > 0) StartCoroutine(animator.DealCardsToPlayer(player, ToCards(hand), ShowFace(player), true));
            }

            // The last play is in no hand any more: give it back to its player and throw it at once.
            if (game.LastPlayer >= 0 && game.LastPlay.Count > 0)
            {
                StartCoroutine(animator.DealCardsToPlayer(game.LastPlayer, ToCards(game.LastPlay), false, true));
                ThrowLastPlay(true);
                if (game.Phase == LiarsPhase.Showdown || game.Phase == LiarsPhase.MatchOver) RevealLastPlay(true);
            }

            animator.FinishDeal();
        }

        RefreshInfo();
        SyncHand(true);
    }

    private void ResetTable()
    {
        CardDealAnimator animator = DealAnimator;
        if (animator != null)
        {
            animator.Initialize(Me);
            animator.ClearAll();
        }

        lastPlayViews.Clear();
        hookedInteractions.Clear();
        selectionOrder.Clear();
        lastCanPlay = null;
    }

    private void ThrowLastPlay(bool instant)
    {
        LiarsGame game = session.Liars;
        int player = game.LastPlayer;
        IReadOnlyList<int> cards = game.LastPlay;
        if (player < 0 || cards.Count == 0) return;

        float unit = thrownCardSpacing * (root != null ? root.transform.lossyScale.x : 1f);
        for (int i = 0; i < cards.Count; i++)
        {
            Card card = Card.FromId(cards[i]);
            List<CardView> hand = DealAnimator.GetHand(player);

            // Same pick as CardDealAnimator: the card itself, else the last card of a remote hand.
            CardView view = DealAnimator.GetCardView(player, card);
            if (view == null && player != Me && hand.Count > 0) view = hand[hand.Count - 1];

            var offset = new Vector3((i - (cards.Count - 1) * 0.5f) * unit, 0f, 0f);
            DealAnimator.PlayCardFaceDown(player, card, offset, instant);
            if (view != null) lastPlayViews.Add(view);

            if (!instant && view != null)
            {
                LeanTween.delayedCall(view.gameObject, i * 0.06f, () => HokmAudioManager.Instance?.PlayCardPlay());
            }
        }
    }

    private void CollectLastPlayToPile()
    {
        if (lastPlayViews.Count == 0 || pileImage == null) return;

        lastPlayViews.Clear();
        DealAnimator.CollectCardsToPoint(pileImage.transform.position, () =>
        {
            RefreshInfo();
            if (pileImage != null)
            {
                LeanTween.scale(pileImage.gameObject, Vector3.one * 1.12f, 0.12f).setLoopPingPong(1);
            }
        }, 0f, false);
    }

    private void RevealLastPlay(bool instant)
    {
        for (int i = 0; i < lastPlayViews.Count; i++)
        {
            CardView view = lastPlayViews[i];
            if (view == null) continue;

            if (instant)
            {
                view.SetFaceUp(true);
                continue;
            }

            GameObject card = view.gameObject;
            float delay = 0.3f + i * 0.25f;
            LeanTween.rotateY(card, 90f, 0.1f).setDelay(delay).setEaseInQuad().setOnComplete(() =>
            {
                if (view == null) return;
                view.SetFaceUp(true);
                LeanTween.rotateY(card, 0f, 0.1f).setEaseOutQuad();
                LeanTween.scale(card, Vector3.one * 1.15f, 0.12f).setLoopPingPong(1);
            });
        }
    }

    // ══ Local Hand ══

    /// <summary>Applies whose turn it is to the local hand. force also rehooks newly dealt cards.</summary>
    private void SyncHand(bool force)
    {
        if (!modeApplied || session.IsCatchingUp || dealing || DealAnimator == null || Me < 0) return;

        bool canPlay = session.CanLocalLiarsPlay && !requestPending;
        CardInteraction.CanAllCardsInteract = canPlay;

        if (force || lastCanPlay != canPlay)
        {
            lastCanPlay = canPlay;
            DeselectAll();

            List<Card> hand = session.Liars.Phase == LiarsPhase.NotStarted
                ? new List<Card>()
                : ToCards(session.Liars.GetHand(Me));
            DealAnimator.UpdatePlayableState(Me, canPlay ? hand : null, canPlay);
            HookInteractions();
        }

        RefreshButtons();
    }

    private void HookInteractions()
    {
        foreach (CardView view in DealAnimator.GetHand(Me))
        {
            CardInteraction interaction = view != null ? view.GetComponent<CardInteraction>() : null;
            if (interaction == null || !hookedInteractions.Add(interaction)) continue;

            interaction.OnCardSelected += HandleCardSelected;
            interaction.OnCardDeselected += HandleCardDeselected;
        }
    }

    private void HandleCardSelected(CardInteraction picked)
    {
        int pickedId = picked.CardView.Card.Id;
        selectionOrder.Remove(pickedId);
        selectionOrder.Add(pickedId);

        // The devil card is always played on its own, and at most three cards go at once.
        bool pickedDevil = IsDevil(pickedId);
        foreach (CardInteraction other in SelectedInteractions())
        {
            if (other != picked && (pickedDevil || IsDevil(other.CardView.Card.Id))) other.Deselect();
        }

        while (selectionOrder.Count > LiarsSettings.MaxCardsPerPlay)
        {
            int oldest = selectionOrder[0];
            foreach (CardInteraction other in SelectedInteractions())
            {
                if (other.CardView.Card.Id == oldest) other.Deselect();
            }
            selectionOrder.Remove(oldest);
        }

        RefreshButtons();
    }

    private void HandleCardDeselected(CardInteraction card)
    {
        if (card != null && card.CardView != null && card.CardView.Card != null) selectionOrder.Remove(card.CardView.Card.Id);
        RefreshButtons();
    }

    private void OnPlayClicked()
    {
        if (!TrySend(SelectedIds())) RefreshButtons();
    }

    private bool TrySend(List<int> cards)
    {
        if (!session.CanLocalLiarsPlay || requestPending) return false;
        if (!session.Liars.IsLegalPlay(Me, cards)) return false;

        requestPending = true;
        CardInteraction.CanAllCardsInteract = false;
        session.RequestLiarsPlay(cards);
        RefreshButtons();
        return true;
    }

    private void OnLiarClicked()
    {
        if (!session.CanLocalLiarsCall || requestPending) return;

        requestPending = true;
        CardInteraction.CanAllCardsInteract = false;
        session.RequestLiarsCall();
        if (liarButton != null)
        {
            LeanTween.scale(liarButton.gameObject, Vector3.one * 1.2f, 0.1f).setLoopPingPong(1);
        }

        RefreshButtons();
    }

    private void DeselectAll()
    {
        foreach (CardInteraction interaction in SelectedInteractions()) interaction.Deselect();
        selectionOrder.Clear();
    }

    private List<CardInteraction> SelectedInteractions()
    {
        var result = new List<CardInteraction>();
        if (DealAnimator == null || Me < 0) return result;

        foreach (CardView view in DealAnimator.GetHand(Me))
        {
            CardInteraction interaction = view != null ? view.GetComponent<CardInteraction>() : null;
            if (interaction != null && interaction.IsSelected) result.Add(interaction);
        }

        return result;
    }

    private List<int> SelectedIds()
    {
        var ids = new List<int>();
        foreach (int id in selectionOrder)
        {
            foreach (CardInteraction interaction in SelectedInteractions())
            {
                if (interaction.CardView.Card.Id == id) { ids.Add(id); break; }
            }
        }

        return ids;
    }

    // ══ Refresh ══

    /// <summary>Hokm fills names and avatars when trump is chosen, a step this mode does not have.</summary>
    private void RefreshPlayerIdentities()
    {
        if (session.Members == null) return;

        for (int player = 0; player < LiarsGame.PlayerCount && player < session.Members.Count; player++)
        {
            int seat = ui.ToSeatIndex(player);
            string nickname = ui.GetPlayerNickname(player);

            SetSeatText(ui.playerNameTexts, seat, nickname);
            SetSeatText(ui.playerName_OutlineTexts, seat, nickname);
            SetSeatText(ui.playerName_GoldTexts, seat, nickname);

            if (ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length && ui.playerAvatarImages[seat] != null)
            {
                ui.playerAvatarImages[seat].sprite = ui.GetAvatarSprite(session.Members[player].Avatar);
                ui.playerAvatarImages[seat].gameObject.SetActive(true);
            }
        }
    }

    /// <summary>Mirrors each seat's gun so the barrel points at that seat's avatar.</summary>
    private void AimSeatGuns()
    {
        for (int seat = 0; seat < seats.Length; seat++)
        {
            Image gun = seats[seat] != null ? seats[seat].gunImage : null;
            if (gun == null) continue;

            Vector3 scale = gun.transform.localScale;
            scale.x = GunFacing(gun.transform.position, seat);
            gun.transform.localScale = scale;
        }
    }

    /// <summary>The picture's barrel points left: 1 keeps it, -1 mirrors it towards an avatar on the right.</summary>
    private float GunFacing(Vector3 gunPosition, int seat)
    {
        Image avatar = ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length ? ui.playerAvatarImages[seat] : null;
        return avatar != null && avatar.transform.position.x > gunPosition.x ? -1f : 1f;
    }

    private static void SetSeatText(TextMeshProUGUI[] texts, int seat, string value)
    {
        if (texts != null && seat < texts.Length && texts[seat] != null) texts[seat].text = value;
    }

    private void RefreshInfo()
    {
        if (!modeApplied) return;

        LiarsGame game = session.Liars;
        bool started = game.Phase != LiarsPhase.NotStarted;
        if (targetText != null) targetText.text = started ? $"هدف: {TypeName(game.Target)}" : string.Empty;
        if (targetCardImage != null) SetFace(targetCardImage, TypeSprite(game.Target, 0), started ? TypeName(game.Target) : string.Empty);

        // The last play is on its player's slot; the pile holds the plays before it.
        int pileCards = game.PileCount - game.LastPlay.Count;
        if (pileCountText != null) pileCountText.text = game.PileCount > 0 ? game.PileCount.ToString() : string.Empty;
        if (pileImage != null)
        {
            SetFace(pileImage, cardBackSprite != null ? cardBackSprite : ui.cardSpriteData != null ? ui.cardSpriteData.Back : null, string.Empty);
            pileImage.gameObject.SetActive(pileCards > 0);
        }

        RefreshSeats();
        RefreshButtons();
    }

    private void RefreshSeats()
    {
        if (seats == null || session.Liars == null) return;

        LiarsGame game = session.Liars;
        bool started = game.Phase != LiarsPhase.NotStarted;

        for (int seat = 0; seat < seats.Length && seat < LiarsGame.PlayerCount; seat++)
        {
            SeatWidgets widgets = seats[seat];
            if (widgets == null) continue;

            int player = ui.ToPlayerIndex(seat);
            bool alive = !started || game.IsAlive(player);

            if (widgets.deadOverlay != null) widgets.deadOverlay.SetActive(!alive);
            if (widgets.gunImage != null) widgets.gunImage.gameObject.SetActive(alive);
            if (widgets.chanceText != null)
            {
                widgets.chanceText.gameObject.SetActive(alive);
                widgets.chanceText.text = $"{game.ShotsTaken(player)}/{game.Settings.ChamberCount}";
            }

            if (widgets.cardCountText != null)
            {
                int cards = started ? game.GetHand(player).Count : 0;
                bool show = alive && started && player != Me;
                widgets.cardCountText.gameObject.SetActive(show);
                widgets.cardCountText.text = cards > 0 ? $"{cards} کارت" : "دست خالی";
            }
        }
    }

    private void RefreshButtons()
    {
        if (session == null || !session.IsLiarsMode) return;

        List<int> selected = SelectedIds();
        bool canPlay = !requestPending && session.CanLocalLiarsPlay &&
                       session.Liars.IsLegalPlay(Me, selected);
        bool canCall = !requestPending && session.CanLocalLiarsCall;

        if (playButton != null)
        {
            playButton.gameObject.SetActive(session.CanLocalLiarsPlay && selected.Count > 0);
            playButton.interactable = canPlay;
        }

        if (liarButton != null)
        {
            liarButton.gameObject.SetActive(session.CanLocalLiarsCall);
            liarButton.interactable = canCall;
        }
    }

    // ══ Card Faces ══

    // Liars card ids (0..22) are used directly as Hokm card ids, so every card is unique
    // for CardDealAnimator; the face comes from here instead of the Hokm card.
    private static List<Card> ToCards(IReadOnlyList<int> ids)
    {
        var cards = new List<Card>(ids.Count);
        for (int i = 0; i < ids.Count; i++) cards.Add(Card.FromId(ids[i]));
        return cards;
    }

    private Sprite ResolveFace(Card card)
    {
        if (session == null || session.Liars == null || !session.Liars.IsValidCardId(card.Id)) return null;
        return TypeSprite(session.Liars.GetCardType(card.Id), card.Id);
    }

    private Sprite TypeSprite(LiarsCardType type, int cardId)
    {
        // Copies of the same rank show different suits.
        var suit = (Suit)(cardId % 4);
        switch (type)
        {
            case LiarsCardType.King: return kingSprite != null ? kingSprite : SkinSprite(suit, Rank.King);
            case LiarsCardType.Queen: return queenSprite != null ? queenSprite : SkinSprite(suit, Rank.Queen);
            case LiarsCardType.Ace: return aceSprite != null ? aceSprite : SkinSprite(suit, Rank.Ace);
            case LiarsCardType.Joker: return jokerSprite != null ? jokerSprite : SkinSprite(suit, Rank.Jack);
            default: return devilSprite != null ? devilSprite : SkinSprite(Suit.Spades, Rank.Two);
        }
    }

    private Sprite SkinSprite(Suit suit, Rank rank)
    {
        return ui != null && ui.cardSpriteData != null ? ui.cardSpriteData.Get(new Card(suit, rank)) : null;
    }

    private bool IsDevil(int cardId) => session.Liars.GetCardType(cardId) == LiarsCardType.Devil;

    private bool ShowFace(int player) => player == Me;

    private static void SetFace(Image image, Sprite sprite, string placeholderLabel)
    {
        if (image == null) return;

        image.sprite = sprite;
        image.color = sprite != null ? Color.white : PlaceholderColor;

        TMP_Text text = image.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = sprite != null ? string.Empty : placeholderLabel;
    }

    // ══ Helpers ══

    private void ShowMessage(string message)
    {
        if (messageText == null) return;

        messageText.text = message;
        GameObject target = messageText.gameObject;
        LeanTween.cancel(target);
        target.transform.localScale = Vector3.one * 0.6f;
        LeanTween.scale(target, Vector3.one, 0.3f).setEase(LeanTweenType.easeOutBack);
    }

    private SeatWidgets GetSeatWidgets(int playerIndex)
    {
        int seat = ui.ToSeatIndex(playerIndex);
        return seats != null && seat >= 0 && seat < seats.Length ? seats[seat] : null;
    }

    private Vector3 SeatPosition(int playerIndex)
    {
        SeatWidgets widgets = GetSeatWidgets(playerIndex);
        return widgets != null && widgets.root != null ? widgets.root.position : transform.position;
    }

    public static string TypeName(LiarsCardType type)
    {
        switch (type)
        {
            case LiarsCardType.King: return "شاه";
            case LiarsCardType.Queen: return "بی‌بی";
            case LiarsCardType.Ace: return "آس";
            case LiarsCardType.Joker: return "جوکر";
            default: return "شیطان";
        }
    }
}

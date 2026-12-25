using System;
using System.Collections.Generic;
using Hokm;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Offers the partner's cards to the local player. It animates stand-ins on their own canvas
/// and only hides the real cards, so CardDealAnimator can keep moving, playing and destroying them.
/// One Update moves everything, without tweens or per-frame allocations.
/// </summary>
public sealed class PartnerPeekHand : MonoBehaviour
{
    private const int SortingOrder = 50;
    private const float OpenSeconds = 0.45f;
    private const float PickSeconds = 0.75f;
    private const float Stagger = 0.35f;
    private const float ForwardCardHeights = 0.8f;
    private const float OfferScale = 1.06f;
    // How far a picked card slides out of the fan before it settles over the middle of it.
    private const float PullCardHeights = 0.7f;
    // One small ripple after the cards arrive, from the right card to the left one.
    private const float WaveCardHeights = 0.1f;
    private const float WaveCardSeconds = 0.36f;
    private const float WaveCardDelay = 0.055f;
    private const float MaxStep = 1f / 20f;

    private enum Step { Hidden, Offering, Revealing, Closing }

    private sealed class Slot
    {
        public CardView view;
        public RectTransform rect;
        public CardView real;
        public Vector3 restPosition;
        public float restAngle;
        public bool faceUp;
    }

    // Reports taps on a stand-in card. Child images bubble their clicks up to it.
    private sealed class Tap : MonoBehaviour, IPointerClickHandler
    {
        public Action clicked;
        public void OnPointerClick(PointerEventData eventData) => clicked?.Invoke();
    }

    private readonly List<Slot> pool = new List<Slot>(13);
    private HokmUIManager ui;
    private RectTransform rect;
    private CanvasGroup group;
    private Canvas canvas;
    private Slot picked;
    private Step step = Step.Hidden;
    private int count;
    private float open, pick, hold, revealSeconds, waveTime;

    /// <summary>Raised when the player taps a card, before it turns over.</summary>
    public event Action Picked;
    /// <summary>Raised when every card is back and the real hand is visible again.</summary>
    public event Action Closed;

    public bool IsBusy => step != Step.Hidden;
    public bool IsOffering => step == Step.Offering;

    public static PartnerPeekHand Create(HokmUIManager ui)
    {
        var host = new GameObject("PartnerPeekHand", typeof(RectTransform));
        host.SetActive(false);
        Canvas parent = ui.dealAnimator.GetComponentInParent<Canvas>(true).rootCanvas;
        host.layer = parent.gameObject.layer;
        host.transform.SetParent(parent.transform, false);

        var hand = host.AddComponent<PartnerPeekHand>();
        hand.ui = ui;
        hand.rect = (RectTransform)host.transform;
        hand.rect.anchorMin = Vector2.zero;
        hand.rect.anchorMax = Vector2.one;
        hand.rect.offsetMin = hand.rect.offsetMax = Vector2.zero;
        hand.canvas = host.AddComponent<Canvas>();
        host.AddComponent<GraphicRaycaster>();
        hand.group = host.AddComponent<CanvasGroup>();
        return hand;
    }

    public bool Offer(int partnerIndex, float secondsToShow)
    {
        if (IsBusy) return false;

        count = 0;
        foreach (CardView real in ui.dealAnimator.GetHand(partnerIndex))
        {
            if (real == null || real.Card == null) continue;
            Bind(count++, real);
        }
        if (count == 0) return false;

        for (int i = count; i < pool.Count; i++) pool[i].view.gameObject.SetActive(false);

        picked = null;
        open = pick = hold = waveTime = 0f;
        revealSeconds = secondsToShow;
        step = Step.Offering;
        group.blocksRaycasts = true;
        gameObject.SetActive(true);
        // Unity ignores overrideSorting while the canvas is inactive.
        canvas.overrideSorting = true;
        canvas.sortingOrder = SortingOrder;
        Pose();
        for (int i = 0; i < count; i++) SetRealVisible(pool[i].real, false);
        return true;
    }

    /// <summary>Sends the cards back. A card already being shown finishes first.</summary>
    public void CancelOffer()
    {
        if (step != Step.Offering) return;
        group.blocksRaycasts = false;
        step = Step.Closing;
    }

    /// <summary>The partner played this card, so the real one has to be seen leaving the hand.</summary>
    public void ReleaseCard(Card card)
    {
        if (!IsBusy || card == null) return;
        for (int i = 0; i < count; i++)
        {
            Slot slot = pool[i];
            if (slot.real == null || slot.real.Card == null || slot.real.Card.Id != card.Id) continue;
            SetRealVisible(slot.real, true);
            slot.real = null;
            slot.view.gameObject.SetActive(false);
            if (slot != picked) return;
            picked = null;
            pick = 0f;
            step = Step.Closing;
            return;
        }
    }

    public void HideNow()
    {
        if (!IsBusy) return;
        step = Step.Hidden;
        for (int i = 0; i < count; i++)
        {
            SetRealVisible(pool[i].real, true);
            pool[i].real = null;
        }
        picked = null;
        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    private void Bind(int index, CardView real)
    {
        if (index >= pool.Count)
        {
            CardView view = Instantiate(ui.cardPrefab, rect);
            CardInteraction interaction = view.GetComponent<CardInteraction>();
            if (interaction != null) Destroy(interaction);
            var created = new Slot { view = view, rect = (RectTransform)view.transform };
            view.gameObject.AddComponent<Tap>().clicked = () => Choose(created);
            pool.Add(created);
        }

        Slot slot = pool[index];
        slot.real = real;
        slot.view.gameObject.SetActive(true);
        slot.view.transform.SetSiblingIndex(index);
        // The real card always starts face down here, so its face is not visible before a pick.
        slot.view.Init(real.Card, ui.cardSpriteData, false);
        slot.faceUp = false;

        var source = (RectTransform)real.transform;
        slot.rect.anchorMin = source.anchorMin;
        slot.rect.anchorMax = source.anchorMax;
        slot.rect.pivot = source.pivot;
        slot.rect.sizeDelta = source.sizeDelta;
    }

    private void Choose(Slot slot)
    {
        if (step != Step.Offering || slot.real == null || open < 0.6f) return;
        picked = slot;
        hold = revealSeconds;
        step = Step.Revealing;
        group.blocksRaycasts = false;
        HokmAudioManager.Instance?.PlayCardPlay();
        Picked?.Invoke();
    }

    private void Update()
    {
        // A long frame slows the motion a little instead of making the cards jump.
        float delta = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        if (open >= 1f) waveTime += delta;

        if (step == Step.Closing)
        {
            open = Mathf.MoveTowards(open, 0f, delta / OpenSeconds);
            if (open <= 0f) { HideNow(); return; }
        }
        else
        {
            open = Mathf.MoveTowards(open, 1f, delta / OpenSeconds);
        }

        if (step == Step.Revealing)
        {
            if (hold > 0f)
            {
                pick = Mathf.MoveTowards(pick, 1f, delta / PickSeconds);
                if (pick >= 1f) hold -= delta;
            }
            else
            {
                pick = Mathf.MoveTowards(pick, 0f, delta / PickSeconds);
                if (pick <= 0f) step = Step.Closing;
            }
        }

        Pose();
    }

    private void Pose()
    {
        float height = pool[0].rect.rect.height * rect.lossyScale.y;
        Vector3 forward = Vector3.down * (height * ForwardCardHeights);

        for (int i = 0; i < count; i++)
        {
            Slot slot = pool[i];
            if (slot.real != null)
            {
                // Follow the real card: the fan can re-spread while it is being offered.
                slot.restPosition = slot.real.transform.position;
                slot.restAngle = slot.real.transform.eulerAngles.z;
            }

            float delay = count > 1 ? Stagger * i / (count - 1) : 0f;
            float raised = Smooth(Mathf.Clamp01(open * (1f + Stagger) - delay));
            // The partner's fan is upside down, so card 0 is the rightmost one on screen.
            float ripple = Mathf.Sin(Mathf.Clamp01((waveTime - i * WaveCardDelay) / WaveCardSeconds) * Mathf.PI);

            Vector3 position = slot.restPosition + forward * raised +
                               Vector3.up * (ripple * ripple * raised * height * WaveCardHeights);
            float angle = slot.restAngle;
            float scale = Mathf.Lerp(1f, OfferScale, raised);
            float flip = 1f;

            if (slot == picked)
            {
                // Everything depends on pick alone, so the way back is the exact reverse.
                float glide = Smooth(Mathf.InverseLerp(0.2f, 1f, pick));
                float pull = Mathf.Sin(pick * Mathf.PI);
                Vector3 outward = Quaternion.Euler(0f, 0f, angle) * Vector3.up;
                position = Vector3.LerpUnclamped(position, FanMiddle() + forward * raised, glide) +
                           outward * (pull * pull * height * PullCardHeights);

                // The partner's cards are upside down, so turning one over its short edge
                // leaves the face upright without spinning the card.
                float turn = Smooth(Mathf.InverseLerp(0.25f, 0.75f, pick));
                flip = Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(turn * Mathf.PI)));
                bool faceUp = turn >= 0.5f;
                angle = Mathf.LerpAngle(angle, 180f, glide) + (faceUp ? 180f : 0f);
                if (faceUp != slot.faceUp)
                {
                    slot.faceUp = faceUp;
                    slot.view.SetFaceUp(faceUp);
                    // The card is edge-on here, so changing the draw order cannot be seen.
                    if (faceUp) slot.rect.SetAsLastSibling();
                    else slot.rect.SetSiblingIndex(i);
                }
            }

            slot.rect.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
            slot.rect.localScale = new Vector3(scale, scale * flip, 1f);
        }
    }

    private Vector3 FanMiddle() =>
        (pool[(count - 1) / 2].restPosition + pool[count / 2].restPosition) * 0.5f;

    private static float Smooth(float value) => value * value * (3f - 2f * value);

    private static void SetRealVisible(CardView real, bool visible)
    {
        if (real == null) return;
        CanvasGroup realGroup = real.GetComponent<CanvasGroup>();
        if (realGroup == null) realGroup = real.gameObject.AddComponent<CanvasGroup>();
        realGroup.alpha = visible ? 1f : 0f;
    }
}

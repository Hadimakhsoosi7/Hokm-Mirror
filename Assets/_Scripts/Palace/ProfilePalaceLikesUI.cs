using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ProfilePalaceLikesUI : MonoBehaviour
{
    [SerializeField] private Button likeButton;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private Image heartImage;
    [SerializeField] private Sprite emptyHeart;
    [SerializeField] private Sprite filledHeart;
    [SerializeField] private ProfilePalaceLikeAnimation celebration;
    [SerializeField] private ProfilePalaceLikePaymentUI paymentPanel;

    private readonly object responseGate = new object();
    private PalaceLikeState state, pending;
    private int version, pendingVersion;
    private bool pendingMutation, initialized, busy, mutationRequest;
    private float requestStarted;
    private string accountId;
    private bool celebratePendingLike;
    private int requestedCashCost;
    private bool openPaymentAfterStatus;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        if (likeButton) likeButton.onClick.AddListener(OnLikeClicked);
        if (countText) { GachaText.DetachLocalization(countText); countText.text = "—"; }
        if (likeButton) likeButton.interactable = false;
        SetHeart(false);
    }

    private void OnDestroy()
    {
        if (likeButton) likeButton.onClick.RemoveListener(OnLikeClicked);
    }

    private void OnDisable()
    {
        if (paymentPanel) paymentPanel.Hide();
        version++;
        busy = false;
        StopCelebration();
        lock (responseGate) pending = null;
    }

    public void Clear()
    {
        Initialize();
        if (paymentPanel) paymentPanel.Hide();
        StopCelebration();
        version++;
        state = null;
        accountId = null;
        busy = false;
        lock (responseGate) pending = null;
        if (countText) countText.text = "—";
        if (likeButton) likeButton.interactable = false;
        SetHeart(false);
        gameObject.SetActive(false);
    }

    public void Show(string targetAccountId)
    {
        Initialize();
        if (paymentPanel) paymentPanel.Hide();
        StopCelebration();
        accountId = targetAccountId;
        state = null;
        gameObject.SetActive(true);
        if (countText) countText.text = "…";
        SetHeart(false);
        Request(null);
    }

    private void OnLikeClicked()
    {
        if (busy || string.IsNullOrEmpty(accountId)) return;
        if (state != null && !state.CanLike) return;
        Request(null, showPayment: true);
    }

    private void ShowPayment()
    {
        if (state == null) return;
        if (!state.CanLike) return;

        if (!paymentPanel) return;
        int ticket = version;
        string target = accountId;
        long revision = state.Revision;
        int unitCost = state.LikeCost;
        paymentPanel.Show(unitCost, quantity =>
        {
            if (this == null || !isActiveAndEnabled || busy || ticket != version || target != accountId ||
                state == null || state.Revision != revision || state.LikeCost != unitCost || !state.CanLike) return;
            Request(true, quantity);
        });
    }

    private void Request(bool? liked, int quantity = 1, bool showPayment = false)
    {
        openPaymentAfterStatus = showPayment;
        if (liked.HasValue)
        {
            StopCelebration();
            celebratePendingLike = liked.Value;
            requestedCashCost = checked(quantity * state.LikeCost);
        }
        int ticket = ++version;
        busy = true;
        mutationRequest = liked.HasValue;
        requestStarted = Time.unscaledTime;
        if (likeButton) likeButton.interactable = false;
        Action<PalaceLikeState> receive = value =>
        {
            // RPC callbacks only enqueue data. Unity objects are updated on the main thread.
            lock (responseGate)
            {
                if (ticket != System.Threading.Volatile.Read(ref version)) return;
                pending = value;
                pendingVersion = ticket;
                pendingMutation = liked.HasValue;
            }
        };
        if (liked.HasValue) PalaceLikesClient.Like(accountId, state.Revision, quantity, state.LikeCost, receive);
        else PalaceLikesClient.GetStatus(accountId, receive);
    }

    private void Update()
    {
        PalaceLikeState received;
        int ticket;
        bool wasMutation;
        lock (responseGate) { received = pending; ticket = pendingVersion; wasMutation = pendingMutation; pending = null; }
        if (received != null && ticket == version)
        {
            busy = false;
            if (wasMutation)
                AnalyticsManager.Track("palace_action", new { schema_v = 2, action = "like",
                    result = !received.Success ? "unknown" : received.Changed && received.WalletChanged ? "success" : "unchanged" });
            if (received.Success)
            {
                bool showPayment = openPaymentAfterStatus && !wasMutation;
                openPaymentAfterStatus = false;
                state = received;
                accountId = received.AccountId;
                if (countText) countText.text = PalaceLikesClient.FormatCount(received.Count);
                SetHeart(received.LikedByMe);
                if (likeButton) likeButton.interactable = received.CanLike;
                if (wasMutation || received.WalletChanged) CurrencyManager.Refresh();
                gameObject.SetActive(received.Available);
                if (celebratePendingLike && received.LikedByMe && received.Available &&
                    (received.Changed || received.WalletChanged) && celebration)
                    celebration.Play();
                celebratePendingLike = false;
                if (showPayment && received.Available && received.CanLike) ShowPayment();
            }
            else if (wasMutation)
            {
                // A lost reply may follow a payment. Re-read before allowing another tap.
                CurrencyManager.Refresh();
                Request(null, showPayment: received.ErrorCode == "PriceChanged");
                if (received.ErrorCode == "InsufficientCash" && NotEnoughCurrencyManager.Instance != null)
                    NotEnoughCurrencyManager.Instance.HandleCashShortage(requestedCashCost, null, true);
            }
            else RestoreAfterFailure();
        }
        if (busy && Time.unscaledTime - requestStarted > 15f)
        {
            version++;
            busy = false;
            if (mutationRequest) { CurrencyManager.Refresh(); Request(null); }
            else RestoreAfterFailure();
        }
    }

    private void RestoreAfterFailure()
    {
        openPaymentAfterStatus = false;
        if (countText) countText.text = state == null ? "—" : PalaceLikesClient.FormatCount(state.Count);
        SetHeart(state != null && state.LikedByMe);
        if (likeButton) likeButton.interactable = state == null || state.CanLike;
    }

    private void SetHeart(bool liked)
    {
        if (heartImage) heartImage.sprite = liked ? filledHeart : emptyHeart;
    }

    private void StopCelebration()
    {
        celebratePendingLike = false;
        if (celebration) celebration.Stop();
    }
}

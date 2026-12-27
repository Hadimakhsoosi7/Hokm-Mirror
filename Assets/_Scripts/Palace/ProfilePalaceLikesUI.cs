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

    private readonly object responseGate = new object();
    private PalaceLikeState state, pending;
    private int version, pendingVersion;
    private bool pendingMutation, initialized, busy, mutationRequest;
    private float requestStarted;
    private string accountId;
    private bool celebratePendingLike;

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
        version++;
        busy = false;
        StopCelebration();
        lock (responseGate) pending = null;
    }

    public void Clear()
    {
        Initialize();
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
        if (state == null) { Request(null); return; }
        if (state.LikedByMe) { ShowAlreadyLiked(); return; }
        if (!state.CanLike || state.LikedByMe) return;

        var currency = NotEnoughCurrencyManager.Instance;
        if (currency == null) return;
        int ticket = version;
        string target = accountId;
        long revision = state.Revision;
        currency.ConfirmCashPayment(state.LikeCost, "با پرداخت ۱ اسکناس این قصر را لایک می‌کنید؟", () =>
        {
            if (this == null || !isActiveAndEnabled || busy || ticket != version || target != accountId ||
                state == null || state.Revision != revision || !state.CanLike || state.LikedByMe) return;
            Request(true);
        });
    }

    private void Request(bool? liked)
    {
        if (liked.HasValue)
        {
            StopCelebration();
            celebratePendingLike = liked.Value;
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
        if (liked.HasValue) PalaceLikesClient.Like(accountId, state.Revision, receive);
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
                    result = !received.Success ? "unknown" : received.AlreadyLiked ? "blocked" :
                        received.LikedByMe && received.WalletChanged ? "success" : "unknown" });
            if (received.Success)
            {
                state = received;
                accountId = received.AccountId;
                if (countText) countText.text = PalaceLikesClient.FormatCount(received.Count);
                SetHeart(received.LikedByMe);
                if (likeButton) likeButton.interactable = received.CanLike || received.LikedByMe;
                if (wasMutation || received.WalletChanged) CurrencyManager.Refresh();
                gameObject.SetActive(received.Available);
                if (wasMutation && received.AlreadyLiked) ShowAlreadyLiked();
                if (celebratePendingLike && received.LikedByMe && received.Available && !received.AlreadyLiked && celebration)
                    celebration.Play();
                celebratePendingLike = false;
            }
            else if (wasMutation)
            {
                // A lost reply may follow a payment. Re-read before allowing another tap.
                CurrencyManager.Refresh();
                Request(null);
                if (received.ErrorCode == "InsufficientCash" && NotEnoughCurrencyManager.Instance != null)
                    NotEnoughCurrencyManager.Instance.HandleCashShortage(1, null, true);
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
        if (countText) countText.text = state == null ? "—" : PalaceLikesClient.FormatCount(state.Count);
        SetHeart(state != null && state.LikedByMe);
        if (likeButton) likeButton.interactable = state == null || state.CanLike || state.LikedByMe;
    }

    private void ShowAlreadyLiked()
    {
        var popup = FindFirstObjectByType<ComingSoonController>(FindObjectsInactive.Include);
        if (popup != null)
            popup.ShowMessage("قبلاً لایک کرده‌اید", "این قصر را قبلاً لایک کرده‌اید؛ هر قصر را فقط یک‌بار می‌توان لایک کرد.");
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

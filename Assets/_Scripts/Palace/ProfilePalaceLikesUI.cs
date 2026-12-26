using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ProfilePalaceLikesUI : MonoBehaviour
{
    [SerializeField] private Button likeButton;
    [SerializeField] private TMP_Text countText;

    private readonly object responseGate = new object();
    private PalaceLikeState state, pending;
    private int version, pendingVersion;
    private bool pendingLike, initialized, busy, likeRequest;
    private float requestStarted;
    private string accountId;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        if (likeButton) likeButton.onClick.AddListener(OnLikeClicked);
        if (countText) { GachaText.DetachLocalization(countText); countText.text = "—"; }
        if (likeButton) likeButton.interactable = false;
    }

    private void OnDestroy()
    {
        if (likeButton) likeButton.onClick.RemoveListener(OnLikeClicked);
    }

    private void OnDisable()
    {
        version++;
        busy = false;
        lock (responseGate) pending = null;
    }

    public void Clear()
    {
        Initialize();
        version++;
        state = null;
        accountId = null;
        busy = false;
        lock (responseGate) pending = null;
        if (countText) countText.text = "—";
        if (likeButton) likeButton.interactable = false;
        gameObject.SetActive(false);
    }

    public void Show(string targetAccountId)
    {
        Initialize();
        accountId = targetAccountId;
        state = null;
        gameObject.SetActive(true);
        if (countText) countText.text = "…";
        Request(false);
    }

    private void OnLikeClicked()
    {
        if (busy || string.IsNullOrEmpty(accountId)) return;
        if (state == null) { Request(false); return; }
        if (state.CanLike && !state.LikedByMe) Request(true);
    }

    private void Request(bool like)
    {
        int ticket = ++version;
        busy = true;
        likeRequest = like;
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
                pendingLike = like;
            }
        };
        if (like) PalaceLikesClient.Like(accountId, receive);
        else PalaceLikesClient.GetStatus(accountId, receive);
    }

    private void Update()
    {
        PalaceLikeState received;
        int ticket;
        bool wasLike;
        lock (responseGate) { received = pending; ticket = pendingVersion; wasLike = pendingLike; pending = null; }
        if (received != null && ticket == version)
        {
            busy = false;
            if (received.Success)
            {
                state = received;
                accountId = received.AccountId;
                if (countText) countText.text = PalaceLikesClient.FormatCount(received.Count);
                if (likeButton) likeButton.interactable = received.CanLike && !received.LikedByMe;
                gameObject.SetActive(received.Available);
            }
            else if (wasLike)
            {
                // A failed/lost reply may follow a committed like. Re-read before allowing another tap.
                Request(false);
            }
            else RestoreAfterFailure();
        }
        if (busy && Time.unscaledTime - requestStarted > 15f)
        {
            version++;
            busy = false;
            if (likeRequest) Request(false);
            else RestoreAfterFailure();
        }
    }

    private void RestoreAfterFailure()
    {
        if (countText) countText.text = state == null ? "—" : PalaceLikesClient.FormatCount(state.Count);
        if (likeButton) likeButton.interactable = state == null || (state.CanLike && !state.LikedByMe);
    }
}

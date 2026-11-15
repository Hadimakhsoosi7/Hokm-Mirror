using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows a delivered purchase (own purchase or a gift bought on the website) before its cash flies to the header.
// The reward is already granted on the server; this panel only presents it.
// Until the player presses claim, the header shows the balance without these rewards (see HeldCash/HeldCoin).
//
// Two sources:
// - Website purchases: ClientFlexData.Shop.Rewards (written by the server, removed by the AckWebReward RPC),
//   so they survive app restarts until claimed. WebPurchaseClaimer opens them in the menu.
// - In-app shop purchases of this session: shown right away.
public class PurchaseRewardPanelUI : MonoBehaviour
{
    private const string GiftTitle = "هدیه گرفتی!";
    private const string GiftDefaultMessage = "یه دوست برات اسکناس خریده!";
    private const string GiftButton = "دریافت هدیه";

    private const string PurchaseTitle = "خرید انجام شد!";
    private const string PurchaseMessage = "خریدت با موفقیت انجام شد، اسکناس‌هات آماده‌ست!";
    private const string PurchaseButton = "دریافت اسکناس ها";

    private const string LocalIdPrefix = "local:";

    public struct Reward
    {
        public string Id;
        public int Cash;
        public int Coin;
        public bool IsGift;
        public string Message;
    }

    [SerializeField] private RTLTextMeshPro[] titleTexts;
    [SerializeField] private RTLTextMeshPro messageText;
    [SerializeField] private RTLTextMeshPro amountText;
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;
    [SerializeField] private RectTransform vfxStartPoint;

    private static readonly List<Reward> localPending = new List<Reward>();
    private static readonly HashSet<string> claimedServerIds = new HashSet<string>();
    private static readonly List<Reward> serverRewards = new List<Reward>();
    private static string serverRaw;
    private static int localCounter;

    private static bool isShowing;
    private static PurchaseRewardPanelUI showingPanel;
    private Reward current;

    public static bool IsShowing => isShowing;

    // ---------- Pending rewards ----------

    public static string ReadServerRaw()
    {
        try { return TetraServer.ClientFlexData["Shop"]["Rewards"].asStringDef(""); }
        catch { return ""; } // Not logged in yet.
    }

    private static List<Reward> ServerPending()
    {
        string raw = ReadServerRaw();
        if (raw != serverRaw)
        {
            serverRaw = raw;
            serverRewards.Clear();
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    foreach (JToken t in JArray.Parse(raw))
                    {
                        string id = t["Id"]?.ToString();
                        if (string.IsNullOrEmpty(id)) continue;
                        serverRewards.Add(new Reward
                        {
                            Id = id,
                            Cash = Mathf.Max(0, t["Cash"]?.Value<int>() ?? 0),
                            Coin = Mathf.Max(0, t["Coin"]?.Value<int>() ?? 0),
                            IsGift = t["Gift"]?.Type == JTokenType.Boolean && t["Gift"].Value<bool>(),
                            Message = t["Message"]?.ToString() ?? ""
                        });
                    }
                }
                catch (System.Exception e)
                {
                    GameLog.LogWarning("[PurchaseRewardPanel] Invalid Shop.Rewards: " + e.Message);
                    serverRewards.Clear();
                }
            }
        }

        var result = new List<Reward>();
        foreach (Reward r in serverRewards)
            if (!claimedServerIds.Contains(r.Id) && (r.Cash > 0 || r.Coin > 0)) result.Add(r);
        return result;
    }

    public static bool HasServerPending => ServerPending().Count > 0;

    // Granted on the server but not claimed in the panel yet; the header hides these.
    public static int HeldCash
    {
        get
        {
            int sum = 0;
            foreach (Reward r in localPending) sum += r.Cash;
            foreach (Reward r in ServerPending()) sum += r.Cash;
            return sum;
        }
    }

    public static int HeldCoin
    {
        get
        {
            int sum = 0;
            foreach (Reward r in localPending) sum += r.Coin;
            foreach (Reward r in ServerPending()) sum += r.Coin;
            return sum;
        }
    }

    // In-app purchase: opens right away. Returns false when the panel is not in the loaded scene.
    public static bool EnqueueLocal(int cash, int coin, bool isGift = false, string message = "")
    {
        if (cash <= 0 && coin <= 0) return true;
        if (FindPanel() == null) return false;

        localPending.Add(new Reward { Id = LocalIdPrefix + (++localCounter), Cash = cash, Coin = coin, IsGift = isGift, Message = message });
        CurrencyManager.NotifyDisplayChanged();
        TryShowNext(false);
        return true;
    }

    // Opens the next reward if the panel is free. Website rewards only when the caller allows (menu is idle).
    public static bool TryShowNext(bool allowServerRewards)
    {
        if (isShowing) return false;
        PurchaseRewardPanelUI panel = FindPanel();
        if (panel == null) return false;

        Reward next;
        if (localPending.Count > 0)
        {
            next = localPending[0];
        }
        else
        {
            if (!allowServerRewards) return false;
            List<Reward> server = ServerPending();
            if (server.Count == 0) return false;
            next = server[0];
        }

        panel.Show(next);
        return true;
    }

    private static PurchaseRewardPanelUI FindPanel()
    {
        return FindFirstObjectByType<PurchaseRewardPanelUI>(FindObjectsInactive.Include);
    }

    private static void MarkClaimed(Reward reward)
    {
        if (reward.Id != null && reward.Id.StartsWith(LocalIdPrefix))
        {
            localPending.RemoveAll(r => r.Id == reward.Id);
            return;
        }

        claimedServerIds.Add(reward.Id);
        AckOnServer(reward.Id);
    }

    // Display only: if this fails, the panel simply shows this reward again next time. Cash is never re-granted.
    private static void AckOnServer(string id)
    {
        Entity entity = TetraServer.EntityManager.GetEntity("Economy", "Manager");
        if (entity == null) return;

        var request = new FlexData();
        request["Id"].asString = id;
        entity.RPC("AckWebReward", (RPCCallBack cb) =>
        {
            if (!cb.Success) GameLog.LogWarning("[PurchaseRewardPanel] AckWebReward failed for " + id);
        }, request);
    }

    // ---------- Panel ----------

    private void Show(Reward reward)
    {
        isShowing = true;
        showingPanel = this;
        current = reward;

        foreach (RTLTextMeshPro title in titleTexts)
            if (title != null) title.text = reward.IsGift ? GiftTitle : PurchaseTitle;

        // Message comes from another player: never let it carry rich text tags.
        messageText.richText = false;
        messageText.text = reward.IsGift
            ? (string.IsNullOrWhiteSpace(reward.Message) ? GiftDefaultMessage : reward.Message)
            : PurchaseMessage;

        amountText.text = (reward.Cash > 0 ? reward.Cash : reward.Coin).ToString("N0");
        if (claimButtonText != null) claimButtonText.text = reward.IsGift ? GiftButton : PurchaseButton;

        claimButton.interactable = true;
        claimButton.onClick.RemoveListener(OnClaimClicked);
        claimButton.onClick.AddListener(OnClaimClicked);

        AutoPanelAnimator.OpenPopup(gameObject);
    }

    private void OnClaimClicked()
    {
        claimButton.interactable = false;

        Reward reward = current;
        MarkClaimed(reward);

        Vector3 start = vfxStartPoint != null ? vfxStartPoint.position : claimButton.transform.position;
        CurrencyUI ui = FindFirstObjectByType<CurrencyUI>();
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;

        // Header counts from (balance - held before) up to (balance - held now) while the tokens fly.
        if (ui != null)
        {
            if (reward.Cash > 0) ui.PrepareCashReward(CurrencyManager.Cash, reward.Cash);
            if (reward.Coin > 0) ui.PrepareMatchCoinReward(CurrencyManager.Coin, reward.Coin);
        }

        // The next reward opens once these tokens reach the header, so the counters don't jump.
        int flying = 0;
        System.Action landed = () =>
        {
            if (--flying > 0) return;
            isShowing = false;
            TryShowNext(false); // Further website rewards are opened by WebPurchaseClaimer.
        };

        if (reward.Cash > 0)
        {
            if (vfx != null)
            {
                flying++;
                vfx.PlayCurrencyVFX(start, reward.Cash, CurrencyVFXManager.CurrencyType.Cash,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: landed,
                    onProgress: p => { if (ui != null) ui.SetCashRewardProgress(p); });
            }
            else if (ui != null) ui.SetCashRewardProgress(1f);
        }

        if (reward.Coin > 0)
        {
            if (vfx != null)
            {
                flying++;
                vfx.PlayCurrencyVFX(start, reward.Coin, CurrencyVFXManager.CurrencyType.Coin,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: landed,
                    onProgress: p => { if (ui != null) ui.SetMatchCoinRewardProgress(p); });
            }
            else if (ui != null) ui.SetMatchCoinRewardProgress(1f);
        }

        AutoPanelAnimator.ClosePopup(gameObject);
        if (flying == 0)
        {
            flying = 1;
            landed();
        }
    }

    private void OnDestroy()
    {
        // Scene change while open: the unclaimed reward stays pending and opens again in the menu.
        if (showingPanel == this)
        {
            showingPanel = null;
            isShowing = false;
        }
    }

#if UNITY_EDITOR
    [UnityEngine.ContextMenu("Preview Gift (no server)")]
    private void PreviewGift() => EnqueueLocal(35, 0, true, "سلام رفیق، هدیه واست دارم...");

    [UnityEngine.ContextMenu("Preview Own Purchase (no server)")]
    private void PreviewPurchase() => EnqueueLocal(80, 0);
#endif
}

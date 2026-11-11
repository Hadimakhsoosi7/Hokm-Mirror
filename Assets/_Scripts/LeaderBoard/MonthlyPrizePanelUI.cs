using Newtonsoft.Json.Linq;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MonthlyPrizePanelUI : MonoBehaviour
{
    private const string ClaimText = "دریافت جایزه";
    private const string ClaimingText = "در حال دریافت";
    private const string RetryText = "تلاش دوباره";

    private static readonly string[] RankNames =
        { "اول", "دوم", "سوم", "چهارم", "پنجم", "ششم", "هفتم", "هشتم", "نهم", "دهم" };

    private static readonly string[] MonthNames =
    {
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
    };

    [SerializeField] private RTLTextMeshPro messageText;
    [SerializeField] private RTLTextMeshPro amountText;
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;

    private bool claiming;

    // Expects the MonthlyPrizes array of CheckAndClaimBadges. Newest month comes first.
    public void ShowIfAny(JArray prizes)
    {
        if (prizes == null || prizes.Count == 0 || claiming || gameObject.activeSelf) return;

        int total = 0;
        foreach (JToken prize in prizes)
            total += prize["Cash"]?.Value<int>() ?? 0;

        if (total <= 0) return;

        Show(total, BuildMessage(prizes));
    }

    private void Show(int totalCash, string message)
    {
        messageText.text = message;
        amountText.text = totalCash.ToString("N0");
        SetClaimState(ClaimText, true);

        claimButton.onClick.RemoveListener(OnClaimClicked);
        claimButton.onClick.AddListener(OnClaimClicked);

        AutoPanelAnimator.OpenPopup(gameObject);
    }

    private static string BuildMessage(JArray prizes)
    {
        if (prizes.Count > 1)
            return "جوایز شما در لیدربرد ماهانه آماده است!";

        int rank = prizes[0]["Rank"]?.Value<int>() ?? 0;
        string board = prizes[0]["Board"]?.ToString() ?? "";
        string rankName = rank >= 1 && rank <= RankNames.Length ? RankNames[rank - 1] : rank.ToString();

        string monthName = "";
        int dash = board.LastIndexOf('-');
        if (dash >= 0 && int.TryParse(board.Substring(dash + 1), out int month) && month >= 1 && month <= 12)
            monthName = MonthNames[month - 1];

        return $"شما نفر {rankName} لیدربرد {monthName} شدید!";
    }

    private void OnClaimClicked()
    {
        if (claiming) return;

        Entity entity = TetraServer.EntityManager.GetEntity(ServerEntities.Leaderboard, ServerEntities.Manager);
        if (entity == null)
        {
            SetClaimState(RetryText, true);
            return;
        }

        claiming = true;
        SetClaimState(ClaimingText, false);

        entity.RPC("CollectMonthlyPrizes", (RPCCallBack cb) =>
        {
            claiming = false;
            if (this == null) return;

            if (!TryReadCollectedCash(cb, out int collected))
            {
                SetClaimState(RetryText, true);
                return;
            }

            PlayCollected(collected);
        }, new FlexData());
    }

    private static bool TryReadCollectedCash(RPCCallBack cb, out int collected)
    {
        collected = 0;
        if (!cb.Success || string.IsNullOrEmpty(cb.Value)) return false;

        try
        {
            JObject json = JObject.Parse(cb.Value);
            if (json["Status"]?.ToString() != "Success") return false;

            if (json["MonthlyPrizes"] is JArray paid)
            {
                foreach (JToken prize in paid)
                    collected += prize["Cash"]?.Value<int>() ?? 0;
            }

            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[MonthlyPrizePanelUI] Response error: {e.Message}");
            return false;
        }
    }

    private void PlayCollected(int collected)
    {
        Vector3 startPosition = claimButton.transform.position;

        if (collected > 0 && CurrencyVFXManager.Instance != null)
        {
            CurrencyVFXManager.Instance.PlayCurrencyVFX(
                startPosition,
                collected,
                CurrencyVFXManager.CurrencyType.Cash,
                CurrencyVFXManager.AnimStyle.Burst);
        }

        CurrencyManager.Refresh();
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private void SetClaimState(string label, bool interactable)
    {
        claimButton.interactable = interactable;
        if (claimButtonText != null) claimButtonText.text = label;
    }

#if UNITY_EDITOR
    // Layout preview only: opens the panel without touching the server.
    [UnityEngine.ContextMenu("Preview Rank 1 (no server)")]
    private void PreviewRankOne()
    {
        Show(900, BuildMessage(new JArray(new JObject { { "Rank", 1 }, { "Board", "monthly_v6_1405-08" } })));
    }
#endif
}

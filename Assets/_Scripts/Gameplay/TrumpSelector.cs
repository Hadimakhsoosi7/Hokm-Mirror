using UnityEngine;
using CardGame.Core;
using CardGame.Visuals;
using System.Collections;
using Tetra;
using CardGame.Network;

public class TrumpSelector : MonoBehaviour
{
    // ─────────────────────────────────────────────────────────
    //  Inspector References
    // ─────────────────────────────────────────────────────────
    public GameObject trumpPanel;
    public TableManager tableManager;
    public UnityEngine.UI.Image trumpDisplayImage;
    public Sprite[] suitIcons;

    // ═════════════════════════════════════════════════════════
    //  UI Events
    // ═════════════════════════════════════════════════════════

    /// <summary>
    /// فقط توسط Button در UI صدا زده میشه (فقط روی حکام اجرا میشه)
    /// </summary>
    public void OnTrumpButtonClicked(int suitIndex)
    {
        // ── بستن پنل ──
        if (trumpPanel != null)
            trumpPanel.SetActive(false);

        if (TetraServer.HasGameSession)
        {
            // ── آنلاین: فقط NetCall بزن ──
            // HokmGameSession.ReceiveTrumpSelection روی همه کلاینت‌ها اجرا میشه
            // پس اینجا دیگه مستقیم صدا نمیزنیم!
            HokmGameSession.Instance.NetCall("ReceiveTrumpSelection", suitIndex);

            Debug.Log($"[TrumpSelector] Online: NetCall ReceiveTrumpSelection({suitIndex}) sent.");
        }
        else
        {
            // ── آفلاین: مستقیم اعمال کن ──
            ApplyTrumpOffline(suitIndex);
        }
    }

    // ═════════════════════════════════════════════════════════
    //  آفلاین
    // ═════════════════════════════════════════════════════════

    /// <summary>
    /// فقط در حالت آفلاین استفاده میشه
    /// </summary>
    private void ApplyTrumpOffline(int suitIndex)
    {
        Suit selectedSuit = (Suit)suitIndex;

        // ── TrickManager ──
        if (TrickManager.Instance != null)
            TrickManager.Instance.SetTrumpSuit(selectedSuit);
        else
            Debug.LogError("[TrumpSelector] TrickManager not found!");

        // ── GameManager آفلاین ──
        if (HokmGameManager.Instance != null)
            HokmGameManager.Instance.OnTrumpSelected(selectedSuit);
        else
            Debug.LogError("[TrumpSelector] HokmGameManager not found!");

        // ── UI ──
        ShowTrumpIndicator(selectedSuit);

        // ── Deal بقیه کارت‌ها ──
        StartCoroutine(HandleRemainingDealsOffline());
    }

    private IEnumerator HandleRemainingDealsOffline()
    {
        yield return new WaitForSeconds(0.3f);

        if (HokmGameManager.Instance == null)
        {
            Debug.LogError("[TrumpSelector] HokmGameManager is null in offline deal!");
            yield break;
        }

        if (tableManager == null)
        {
            Debug.LogError("[TrumpSelector] TableManager is null in offline deal!");
            yield break;
        }

        int hakamIndex = HokmGameManager.Instance.hakamIndex;
        yield return tableManager.DealRoundRobin(hakamIndex, 4, 2);
    }

    // ═════════════════════════════════════════════════════════
    //  آنلاین - صدا زده میشه توسط HokmGameSession
    // ═════════════════════════════════════════════════════════

    /// <summary>
    /// نمایش پنل انتخاب حکم (فقط روی حکام)
    /// توسط HokmGameSession.ReceiveShowTrumpSelector صدا زده میشه
    /// </summary>
    public void ShowPanel()
    {
        if (trumpPanel != null)
        {
            trumpPanel.SetActive(true);
            Debug.Log("[TrumpSelector] Trump panel shown.");
        }
        else
        {
            Debug.LogError("[TrumpSelector] trumpPanel is null!");
        }
    }

    /// <summary>
    /// نمایش آیکون حکم انتخاب‌شده برای همه بازیکن‌ها
    /// توسط HokmGameSession.ReceiveTrumpSelection صدا زده میشه
    /// </summary>
    public void ShowTrumpIndicator(Suit suit)
    {
        UpdateTrumpUI(suit);
        Debug.Log($"[TrumpSelector] Trump indicator shown: {suit}");
    }

    // ═════════════════════════════════════════════════════════
    //  UI Helper
    // ═════════════════════════════════════════════════════════

    private void UpdateTrumpUI(Suit suit)
    {
        if (trumpDisplayImage == null)
        {
            Debug.LogError("[TrumpSelector] trumpDisplayImage is null!");
            return;
        }

        if (suitIcons == null || suitIcons.Length == 0)
        {
            Debug.LogError("[TrumpSelector] suitIcons array is empty!");
            return;
        }

        int index = (int)suit;
        if (index < 0 || index >= suitIcons.Length)
        {
            Debug.LogError($"[TrumpSelector] Suit index {index} out of range " +
                           $"(icons count: {suitIcons.Length})");
            return;
        }

        trumpDisplayImage.sprite = suitIcons[index];
        trumpDisplayImage.gameObject.SetActive(true);
    }
}

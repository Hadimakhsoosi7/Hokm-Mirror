// Dev-only tester: compiled out of release builds (not used in any scene).
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.UI;
using Tetra;

public class FlexDataSyncTester : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button syncTestButton;
    [SerializeField] private Text statusText;

    private bool isSyncing = false;
    private bool isServerReady = false;

    void OnEnable()
    {
        TetraServer.OnLoginToServer += OnServerReady;
    }

    void OnDisable()
    {
        TetraServer.OnLoginToServer -= OnServerReady;
    }

    void Start()
    {
        if (syncTestButton != null)
        {
            syncTestButton.interactable = false;
            syncTestButton.onClick.AddListener(OnTestButtonClicked);
        }

        Log("[TEST] Waiting for server login...");

        if (TetraServer.IsOnline)
        {
            OnServerReady();
        }
    }

    private void OnServerReady()
    {
        isServerReady = true;

        if (syncTestButton != null)
            syncTestButton.interactable = true;

        Log("[TEST] ✅ Server READY — Button enabled!");
    }

    private void OnTestButtonClicked()
    {
        if (!isServerReady || isSyncing) return;

        isSyncing = true;
        if (syncTestButton != null)
            syncTestButton.interactable = false;

        RunSyncTest();
    }

    private void RunSyncTest()
    {
        Log("=======================================");
        Log("[TEST] Starting CLIENT FlexData Sync Test...");
        Log("=======================================");

        // ✅ تغییر ۱: ClientFlexData بجای ProfileFlexData
        bool coinExists = TetraServer.ClientFlexData.Exist("Resource.Coin");
        bool cashExists = TetraServer.ClientFlexData.Exist("Resource.Cash");

        Log($"[TEST] Coin exists: {coinExists}");
        Log($"[TEST] Cash exists: {cashExists}");

        int coinBefore = TetraServer.ClientFlexData["Resource"]["Coin"].asInt;
        int cashBefore = TetraServer.ClientFlexData["Resource"]["Cash"].asInt;

        Log($"[TEST] Coin BEFORE: {coinBefore}");
        Log($"[TEST] Cash BEFORE: {cashBefore}");

        TetraServer.ClientFlexData["Resource"]["Coin"].asInt = coinBefore + 100;
        TetraServer.ClientFlexData["Resource"]["Cash"].asInt = cashBefore + 10;

        int coinAfter = TetraServer.ClientFlexData["Resource"]["Coin"].asInt;
        int cashAfter = TetraServer.ClientFlexData["Resource"]["Cash"].asInt;

        Log($"[TEST] Coin AFTER (local): {coinAfter}");
        Log($"[TEST] Cash AFTER (local): {cashAfter}");

        Log("[TEST] 🔄 Syncing to server...");

        // ✅ تغییر ۲: CheckSyncClientFlexData بجای CheckSyncProfileFlexData
        TetraServer.CheckSyncClientFlexData(() =>
        {
            int coinFinal = TetraServer.ClientFlexData["Resource"]["Coin"].asInt;
            int cashFinal = TetraServer.ClientFlexData["Resource"]["Cash"].asInt;

            Log($"[TEST] Coin FINAL: {coinFinal}");
            Log($"[TEST] Cash FINAL: {cashFinal}");

            if (coinFinal == coinAfter && cashFinal == cashAfter)
            {
                Log("[TEST] ✅ SUCCESS — Synced to CLIENT correctly!");
                SetStatus($"✅ Coin: {coinFinal} | Cash: {cashFinal}");
            }
            else
            {
                Log("[TEST] ⚠️ WARNING — Server overridden values.");
                SetStatus($"⚠️ Coin: {coinFinal} | Cash: {cashFinal}");
            }

            isSyncing = false;
            if (syncTestButton != null)
                syncTestButton.interactable = true;
        });
    }

    private void Log(string message)
    {
        GameLog.Log(message);
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }
}
#endif

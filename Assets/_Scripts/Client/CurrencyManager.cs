using System;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class CurrencyManager
{
    // توجه: نام و گروه انتیتی که اسکریپت LoginOrRegister روی آن در پنل ادمین قرار دارد را اینجا وارد کنید
    private const string ENTITY_GROUP = "Manager"; // جایگزین کنید
    private const string ENTITY_NAME = "Economy"; // جایگزین کنید

    public static event Action<int> OnCoinChanged;
    public static event Action<int> OnCashChanged;

    public static bool IsInitialized { get; private set; }

    public static int Coin => TetraServer.ClientFlexData["Resource"]["Coin"].asIntDef(0);
    public static int Cash => TetraServer.ClientFlexData["Resource"]["Cash"].asIntDef(0);

    public static void Init()
    {
        if (IsInitialized) return;

        TetraServer.ClientFlexData["Resource"].OnChange -= HandleResourceChange;
        TetraServer.ClientFlexData["Resource"].OnChange += HandleResourceChange;

        IsInitialized = true;
        Debug.Log("[CurrencyManager] Initialized and listening to Resource changes.");

        CallLoginOrRegisterRPC();
    }

    private static void CallLoginOrRegisterRPC()
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError($"[CurrencyManager] Entity '{ENTITY_NAME}' in group '{ENTITY_GROUP}' not found! Cannot call LoginOrRegister.");
            return;
        }

        entity.RPC("LoginOrRegister", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                Debug.Log("[CurrencyManager] LoginOrRegister RPC successful.");
                Refresh(); // همگام‌سازی اطلاعات پس از دریافت احتمالی هدیه
            }
            else
            {
                Debug.LogError($"[CurrencyManager] LoginOrRegister RPC failed: {cb.Value}");
            }
        });
    }

    private static void HandleResourceChange(string key, object value, FlexData fd)
    {
        if (key == "Coin")
        {
            OnCoinChanged?.Invoke(fd.asInt);
        }
        else if (key == "Cash")
        {
            OnCashChanged?.Invoke(fd.asInt);
        }
    }

    public static void Refresh(Action onComplete = null)
    {
        TetraServer.CheckSyncClientFlexData(() =>
        {
            OnCoinChanged?.Invoke(Coin);
            OnCashChanged?.Invoke(Cash);
            onComplete?.Invoke();
        });
    }

    public static bool HasEnoughCoin(int amount) => Coin >= amount;
    public static bool HasEnoughCash(int amount) => Cash >= amount;
}

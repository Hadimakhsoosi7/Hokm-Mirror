// Dev-only tester: compiled out of release builds (not used in any scene).
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using UnityEngine.UI;
using Tetra;
using Newtonsoft.Json.Linq;

public class EconomyTester : MonoBehaviour
{
    [SerializeField] private Button getBalanceButton;
    [SerializeField] private Button addCoinButton;
    [SerializeField] private Button deductCoinButton;
    [SerializeField] private Button addCashButton;
    [SerializeField] private Button deductCashButton;
    [SerializeField] private Text resultText;
    [SerializeField] private InputField amountInput;

    private void Start()
    {
        if (getBalanceButton != null) getBalanceButton.onClick.AddListener(TestGetBalance);
        if (addCoinButton != null) addCoinButton.onClick.AddListener(TestAddCoin);
        if (deductCoinButton != null) deductCoinButton.onClick.AddListener(TestDeductCoin);
        if (addCashButton != null) addCashButton.onClick.AddListener(TestAddCash);
        if (deductCashButton != null) deductCashButton.onClick.AddListener(TestDeductCash);
    }

    private void OnDestroy()
    {
        if (getBalanceButton != null) getBalanceButton.onClick.RemoveListener(TestGetBalance);
        if (addCoinButton != null) addCoinButton.onClick.RemoveListener(TestAddCoin);
        if (deductCoinButton != null) deductCoinButton.onClick.RemoveListener(TestDeductCoin);
        if (addCashButton != null) addCashButton.onClick.RemoveListener(TestAddCash);
        if (deductCashButton != null) deductCashButton.onClick.RemoveListener(TestDeductCash);
    }

    private int GetAmount()
    {
        if (amountInput != null && int.TryParse(amountInput.text, out int amount))
            return amount;
        return 100;
    }

    private Entity GetEconomyEntity()
    {
        if (!TetraServer.IsOnline)
        {
            Debug.LogError("[EconomyTester] Not connected to server.");
            if (resultText != null) resultText.text = "Not connected to server.";
            return null;
        }

        Entity economy = TetraServer.EntityManager.GetEntity(ServerEntities.Economy, ServerEntities.Manager);
        if (economy == null)
        {
            Debug.LogError("[EconomyTester] Entity Economy>Manager not found.");
            if (resultText != null) resultText.text = "Economy Entity not found.";
            return null;
        }

        return economy;
    }

    public void TestGetBalance()
    {
        Entity economy = GetEconomyEntity();
        if (economy == null) return;

        if (resultText != null) resultText.text = "Getting balance...";

        economy.RPC("GetBalance", (RPCCallBack cb) =>
        {
            HandleResponse(cb, "GetBalance");
        });
    }

    public void TestAddCoin()
    {
        Entity economy = GetEconomyEntity();
        if (economy == null) return;

        int amount = GetAmount();
        if (resultText != null) resultText.text = $"Adding {amount} coin...";

        economy.RPC("AddCoin", (RPCCallBack cb) =>
        {
            HandleResponse(cb, "AddCoin");
        }, amount);
    }

    public void TestDeductCoin()
    {
        Entity economy = GetEconomyEntity();
        if (economy == null) return;

        int amount = GetAmount();
        if (resultText != null) resultText.text = $"Deducting {amount} coin...";

        economy.RPC("DeductCoin", (RPCCallBack cb) =>
        {
            HandleResponse(cb, "DeductCoin");
        }, amount);
    }

    public void TestAddCash()
    {
        Entity economy = GetEconomyEntity();
        if (economy == null) return;

        int amount = GetAmount();
        if (resultText != null) resultText.text = $"Adding {amount} cash...";

        economy.RPC("AddCash", (RPCCallBack cb) =>
        {
            HandleResponse(cb, "AddCash");
        }, amount);
    }

    public void TestDeductCash()
    {
        Entity economy = GetEconomyEntity();
        if (economy == null) return;

        int amount = GetAmount();
        if (resultText != null) resultText.text = $"Deducting {amount} cash...";

        economy.RPC("DeductCash", (RPCCallBack cb) =>
        {
            HandleResponse(cb, "DeductCash");
        }, amount);
    }

    private void HandleResponse(RPCCallBack cb, string action)
    {
        if (!cb.Success)
        {
            Debug.LogError($"[EconomyTester] {action} error: {cb.Error}");
            if (resultText != null) resultText.text = $"Error: {cb.Error}";
            return;
        }

        if (string.IsNullOrEmpty(cb.Value))
        {
            GameLog.LogWarning($"[EconomyTester] {action} empty response.");
            if (resultText != null) resultText.text = "Empty response.";
            return;
        }

        try
        {
            JObject json = JObject.Parse(cb.Value);
            int coin = (int)json["Coin"];
            int cash = (int)json["Cash"];

            string message = $"Coin: {coin}, Cash: {cash}";
            GameLog.Log($"[EconomyTester] {action} success. {message}");
            if (resultText != null) resultText.text = message;
        }
        catch (Exception e)
        {
            Debug.LogError($"[EconomyTester] {action} parse error: {e.Message}");
            if (resultText != null) resultText.text = $"Parse error: {e.Message}";
        }
    }
}
#endif

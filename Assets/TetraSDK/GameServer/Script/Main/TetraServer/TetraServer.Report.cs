using Newtonsoft.Json.Linq;
using System;

namespace Tetra
{
    public partial class TetraServer
    {
        public class Report
        {
            public static void AccountReport(string AccountId, string Reason, Action OnSuccess, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;
                Input["Reason"] = Reason;

                Request("Report.AccountReport", Input, new Action<ResponseClass>(
                    (ResponseClass res) =>
                    {
                        if (OnSuccess != null)
                            OnSuccess();

                    }), Caller);
            }
            public static void ClanReport(string ClanId, string Reason, Action OnSuccess, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["ClanId"] = AccountId;
                Input["Reason"] = Reason;
                Request("Report.ClanReport", Input, new Action<ResponseClass>(
                    (ResponseClass res) =>
                    {
                        if (OnSuccess != null)
                            OnSuccess();

                    }), Caller);
            }
            public static void GameSessionReport(string SessionId, string Reason, Action OnSuccess, UnityEngine.Object Caller = null)
            {
                JObject Input = new JObject();
                Input["SessionId"] = AccountId;
                Input["Reason"] = Reason;
                Request("Report.GameSessionReport", Input, new Action<ResponseClass>(
                    (ResponseClass res) =>
                    {
                        if (OnSuccess != null)
                            OnSuccess();

                    }), Caller);
            }
        }
    }

}
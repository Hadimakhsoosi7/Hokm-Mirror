using Newtonsoft.Json.Linq;
using System;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        public class GooglePlay
        {
            public static bool IsConnect { get; set; }
            public static string CurrentEmail { get; set; }
            public static string CurrentUserId { get; set; }

            public class AccountInfo
            {
                public bool Exist { get; set; }
                public string LoginToken { get; set; }
                public AccountProfile Profile { get; set; }

                public void Login()
                {
                    if (Exist)
                    {
                        TetraServer.LoginToken = LoginToken;
                        Disconnect();
                    }
                    else
                    {
                        Debug.LogError("Account not exist !");
                    }
                }

                public static AccountInfo Parse(JObject jObject)
                {
                    AccountInfo accountInfo = new AccountInfo();

                    accountInfo.Exist = (bool)jObject["Exist"];
                    if (accountInfo.Exist)
                    {
                        accountInfo.LoginToken = (string)jObject["LoginToken"];
                        accountInfo.Profile = AccountProfile.Pars((JObject)jObject["ProfileData"]);
                        accountInfo.Profile.Owner = (bool)jObject["ProfileData"]["Owner"];
                    }
                    else
                    {
                        accountInfo.Profile = new AccountProfile();
                    }

                    return accountInfo;
                }
            }
            public class Result
            {
                public bool Success;
            }
            public static void SignIn(string Email, string UserId, Action<Result> onResponse)
            {
                JObject Input = new JObject();
                Input["Email"] = Email;
                Input["UserId"] = UserId;
                Request("GooglePlay.SignIn", Input,
                (ResponseClass Response) =>
                {
                    Result result = new Result();
                    if ((bool)Response.result["Success"])
                    {
                        IsConnect = true;
                        CurrentUserId = UserId;
                        CurrentEmail = Email;
                        result.Success = true;
                    }
                    else
                    {
                        IsConnect = false;
                        result.Success = false;
                    }

                    if (onResponse != null)
                        onResponse(result);
                }
                , Instance.gameObject);
            }
            public static void SignOut(Action<Result> onResponse)
            {
                JObject Input = new JObject();
                Input["Language"] = language.ToString();

                Request("GooglePlay.SignOut", Input,
                (ResponseClass Response) =>
                {
                    Result result = new Result();
                    if ((bool)Response.result["Success"])
                    {
                        IsConnect = false;
                        CurrentUserId = null;
                        CurrentEmail = null;

                        result.Success = true;
                    }
                    else
                    {
                        result.Success = false;
                    }

                    if (onResponse != null)
                        onResponse(result);
                }
                , Instance.gameObject);
            }

            public static void FindAccount(string Email, string UserId, Action<AccountInfo> onResponse)
            {
                JObject Input = new JObject();
                Input["Email"] = Email;
                Input["UserId"] = UserId;

                Request("GooglePlay.FindAccount", Input,
                (ResponseClass Response) =>
                {
                    AccountInfo result = AccountInfo.Parse(Response.result);

                    if (onResponse != null)
                        onResponse(result);
                }
                , Instance.gameObject);
            }

        }
    }


}
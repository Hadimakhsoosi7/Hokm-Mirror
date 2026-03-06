using Newtonsoft.Json.Linq;
using System;
namespace Tetra
{
    public partial class TetraServer
    {
        public static class PhoneNumber
        {
            public static string phoneNumber { get; internal set; }
            public static bool isVerifyPhoneNumber { get; internal set; }
            public static void SetPhoneNumber(string phoneNumber, Action<Result> OnResult = null, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Input["phoneNumber"] = phoneNumber;
                Request("PhoneNumber.SetPhoneNumber", Input, new Action<ResponseClass>((x) =>
                {
                    Result result = Result.Parse(x.result);

                    if (result.status == Status.Successful)
                    {
                        PhoneNumber.phoneNumber = phoneNumber;
                        isVerifyPhoneNumber = false;
                    }

                    if (OnResult != null)
                        OnResult(result);

                }), Target);
            }
            public static void RequestVerifyCode(Action<Result> OnResult = null, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Request("PhoneNumber.VerifyRequestCode", Input, new Action<ResponseClass>((x) =>
                {
                    Result result = Result.Parse(x.result);
                    if (OnResult != null)
                        OnResult(result);

                }), Target);
            }
            public static void SetVerifyCode(string code, Action<Result> OnResult = null, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Input["code"] = code;
                Request("PhoneNumber.SetVerifyCode", Input, new Action<ResponseClass>((x) =>
                {
                    Result result = Result.Parse(x.result);

                    if (result.status == Status.Successful)
                        isVerifyPhoneNumber = true;

                    if (OnResult != null)
                        OnResult(result);

                }), Target);
            }
            public static void RemovePhoneNumber(Action<Result> OnResult = null, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Request("PhoneNumber.RemovePhoneNumber", Input, new Action<ResponseClass>((x) =>
                {
                    Result result = Result.Parse(x.result);

                    if (result.status == Status.Successful)
                    {
                        PhoneNumber.phoneNumber = null;
                        isVerifyPhoneNumber = false;
                    }

                    if (OnResult != null)
                        OnResult(result);

                }), Target);
            }

            public class Result
            {
                public Status status { get; set; }
                public string Error { get; set; }

                public static Result Parse(JObject jObject)
                {
                    Result result = new Result();
                    if ((bool)jObject["Success"])
                        result.status = Status.Successful;
                    else
                        result.status = Status.Error;

                    result.Error = (string)jObject["Error"];

                    return result;
                }
            }
            public enum Status
            {
                Successful = 0,
                Error = 1,
            }

        }

    }



}
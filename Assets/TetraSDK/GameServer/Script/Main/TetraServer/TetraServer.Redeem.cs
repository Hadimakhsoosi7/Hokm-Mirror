using Newtonsoft.Json.Linq;
using System;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        public class Redeem
        {
            public enum Status
            {
                Success,
                UnValid,
                Finished,
                ExpiredTime,
                Faild,
            }
            public class Result
            {
                public Status Status { get; set; }
                public FlexData FlexData { get; set; }
            }
            public static void Use(string Code, Action<Result> OnResponse, UnityEngine.Object Target = null)
            {
                JObject Input = new JObject();
                Input["Code"] = Code;
                Request("Redeem.Use", Input, new Action<ResponseClass>(
                    (ResponseClass res) =>
                    {
                        Result result = new Result();
                        string status = (string)res.result["Status"];
                        if (status == "Success")
                        {
                            result.Status = Status.Success;
                            result.FlexData = FlexData.Parse((JObject)res.result["FlexData"]);
                        }
                        else
                        {
                            if (Enum.TryParse<Status>((string)res.result["Error"], out Status s))
                                result.Status = s;
                            else
                                result.Status = Status.Faild;
                        }

                        if (OnResponse != null)
                            OnResponse(result);
                    }));
            }
        }
    }


}
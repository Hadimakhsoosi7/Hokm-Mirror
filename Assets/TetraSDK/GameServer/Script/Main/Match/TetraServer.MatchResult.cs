using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class MatchResult
        {
            public string Id { get; set; }
            public MatchConfig Config { get; set; }
            public Status Status { get; set; }
            public string Error { get; set; }
            public List<SessionMember> Members { get; set; }

            public static MatchResult Parse(JObject jObject)
            {
                MatchResult result = new MatchResult();

                result.Status = (((string)jObject["Status"]) == "Success") ? Status.Success : Status.Faild;
                if (result.Status == Status.Success)
                {
                    result.Id = (string)jObject["GameSession"]["Id"];
                    result.Config = MatchConfig.Parse((JObject)jObject["GameSession"]["Config"]);
                    result.Members = new List<SessionMember>();

                    foreach (JObject j in (JArray)jObject["GameSession"]["Members"])
                    {
                        result.Members.Add(new SessionMember(j));
                    }

                    Instance.CurrentSession.Id = result.Id;
                    Instance.CurrentSession.IdHash = Util.CalculateHash(result.Id);
                    Instance.CurrentSession.Config = result.Config;
                    HasGameSession = true;
                }
                else
                {
                    result.Error = (string)jObject["error"];
                }

                return result;
            }
        }
    }
}
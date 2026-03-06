using Newtonsoft.Json.Linq;
using System;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public partial class Leaderboard
        {

            public static void Get(string LeaderboardName, Action<Result> OnResult, GameObject Target)
            {
                JObject Input = new JObject();
                Input["LeaderboardName"] = LeaderboardName;

                Request("Leaderboard.Get", Input,
                    (ResponseClass Response) =>
                    {

                        if (OnResult != null)
                        {
                            Result leaderboardResult = Result.Parse((JObject)Response.result["Data"]);
                            OnResult(leaderboardResult);
                        }
                    }
                    , Target);
            }
        }
    }
}
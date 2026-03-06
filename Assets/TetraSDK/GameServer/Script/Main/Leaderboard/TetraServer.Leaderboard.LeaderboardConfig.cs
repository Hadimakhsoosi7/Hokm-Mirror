using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace Tetra
{
    public partial class TetraServer
    {
        public partial class Leaderboard
        {


            [System.Serializable()]
            public class LeaderboardConfig
            {
                public string LeaderboardName { get; set; }
                public string ResourceName { get; set; }
                public Resource.TimeLife TimeLife { get; set; }
                public int Tops { get; set; }
                public int Nears { get; set; }
                public List<KeyEntityData> KeyEntitys { get; set; }


                public static LeaderboardConfig Parse(JObject jObject)
                {
                    LeaderboardConfig leaderboardConfig = new LeaderboardConfig();
                    leaderboardConfig.LeaderboardName = (string)jObject["LeaderboardName"];
                    leaderboardConfig.ResourceName = (string)jObject["ResourceName"];
                    leaderboardConfig.TimeLife = (Resource.TimeLife)Enum.Parse(typeof(Resource.TimeLife), (string)jObject["TimeLife"]);
                    leaderboardConfig.Tops = (int)jObject["Tops"];
                    leaderboardConfig.Nears = (int)jObject["Nears"];
                    leaderboardConfig.KeyEntitys = new List<KeyEntityData>();

                    foreach (JObject j in (JArray)jObject["KeyEntitys"])
                        leaderboardConfig.KeyEntitys.Add(KeyEntityData.Parse(j));

                    return leaderboardConfig;
                }
            }
        }
    }
}
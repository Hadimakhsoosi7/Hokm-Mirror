using Newtonsoft.Json.Linq;
using System;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra.Core;

namespace Tetra
{
    public partial class TetraServer
    {
        public partial class Leaderboard
        {
            [Serializable()]
            public partial class Result
            {
                public bool Status { get; set; }

                public LeaderboardConfig Config { get; set; }

                public List<Row> Tops { get; set; }
                public List<Row> Nears { get; set; }
                public List<Row> PrevTops { get; set; }

                public TimeSpan ResetAfter { get; set; }

                public List<Row> TopAndNear
                {
                    get
                    {

                        List<Row> r = Tops.ToList();

                        foreach (Row c in Nears)
                        {
                            if (!r.Exists(i => i.Info.AccountId == c.Info.AccountId))
                                r.Add(c);
                        }
                        r = r.OrderBy(i => i.Rank).ToList();
                        return r;

                    }
                }

                public List<Entity> DataEntities { get; set; }

                public static Result Parse(JObject jObject)
                {
                    Result result = new Result();

                    result.Status = (bool)jObject["Status"];
                    result.Config = LeaderboardConfig.Parse((JObject)jObject["Config"]);
                    result.Tops = new List<Row>();
                    result.Nears = new List<Row>();
                    result.PrevTops = new List<Row>();
                    result.DataEntities = new List<Entity>();
                    result.ResetAfter = (TimeSpan)jObject["ResetAfter"];

                    foreach (JObject j in (JArray)jObject["Tops"])
                        result.Tops.Add(Row.Parse(j));

                    foreach (JObject j in (JArray)jObject["Nears"])
                        result.Nears.Add(Row.Parse(j));

                    foreach (JObject j in (JArray)jObject["PrevTops"])
                        result.PrevTops.Add(Row.Parse(j));

                    foreach (JObject j in (JArray)jObject["DataEntities"])
                        result.DataEntities.Add(Entity.Parse(j));

                    return result;
                }
                public Entity GetEntity(string Key)
                {
                    KeyEntityData keyEntityData = Config.KeyEntitys.Find(i => i.Key.Equals(Key));
                    if (keyEntityData != null)
                    {
                        Entity entity = DataEntities.Find(i => i.name.Equals(keyEntityData.EntityName) && i.group.Equals(keyEntityData.EntityGroup));

                        return entity;
                    }
                    else
                    {
                        return null;
                    }
                }
            }
        }
    }
}

using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace Tetra
{
    [Serializable()]
    public class FinishInfo
    {
        Dictionary<int, float> teams = new Dictionary<int, float>();

        public void SetTeamScore(int TeamId, float Score)
        {
            if (teams.ContainsKey(TeamId))
                teams[TeamId] = Score;
            else
                teams.Add(TeamId, Score);
        }

        public JObject ToJObject()
        {
            JObject jo = new JObject();

            JArray teamsScore = new JArray();
            foreach (KeyValuePair<int, float> i in teams)
            {
                JObject j = new JObject();
                j["TeamId"] = i.Key;
                j["Score"] = i.Value;
                teamsScore.Add(j);
            }
            jo["TeamsScore"] = teamsScore;

            return jo;
        }
    }


}

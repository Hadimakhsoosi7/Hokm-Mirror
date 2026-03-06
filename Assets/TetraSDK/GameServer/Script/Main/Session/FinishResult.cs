
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;

namespace Tetra
{
    [Serializable()]
    public class FinishResult
    {
        private List<KeyEntityData> keyEntityDatas = new List<Tetra.KeyEntityData>();
        private List<Entity> valueEntity = new List<Entity>();

        public string SessionId { get; set; }
        public List<Team> Teams { get; set; }
        public List<SessionMember> Memebers { get; set; }
        public FlexData ClientFlexData { get; set; }
        public float SessionTime { get; set; }
        public Entity GetEntity(string Key)
        {
            KeyEntityData keyEntityData = keyEntityDatas.Find(i => i.Key.Equals(Key));
            if (keyEntityData != null)
            {
                Entity entity = valueEntity.Find(i => i.name.Equals(keyEntityData.EntityName) && i.group.Equals(keyEntityData.EntityGroup));

                return entity;
            }
            else
            {
                return null;
            }
        }

        [Serializable()]
        public class Team
        {
            public int TeamId { get; set; }
            public float Score { get; set; }
            public FlexData ClientFlexData { get; set; }
        }

        public static FinishResult Parse(JObject j)
        {
            if (j == null || j.ToString() == "{}")
                return null;
            FinishResult r = new FinishResult();

            r.keyEntityDatas = Util.JsonToListOfOvjects<KeyEntityData>((string)j["KeyEntities"]);
            r.valueEntity = Util.JsonToListOfOvjects<Entity>((string)j["DataEntities"]);

            r.ClientFlexData = FlexData.Parse((JObject)j["ClientFlexData"]);
            r.SessionId = (string)j["SessionId"];
            r.SessionTime = (float)j["SessionTime"];

            r.Teams = new List<Team>();
            r.Memebers = new List<SessionMember>();

            foreach (JObject team in (JArray)j["TeamsInfo"])
            {
                Team t = new Team();
                t.TeamId = (int)team["TeamId"];
                t.Score = (float)team["Score"];
                t.ClientFlexData = FlexData.Parse((JObject)team["ClientFlexData"]);
                r.Teams.Add(t);
            }

            foreach (JObject mem in (JArray)j["MembersInfo"])
            {
                SessionMember gm = new SessionMember(mem);
                r.Memebers.Add(gm);
            }

            return r;
        }
    }


}

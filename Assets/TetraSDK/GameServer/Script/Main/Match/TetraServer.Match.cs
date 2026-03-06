using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class Match
        {
            public class Buffer
            {
                public int IdHash;
                public byte[] bytes;
            }
            public Match()
            {
                Id = "NONE";
                PacketBuffer = new List<Buffer>();
            }

            public bool IsBind { get; set; }

            public string Id { get; set; }
            public int IdHash { get; set; }
            public MatchConfig Config { get; set; }

            public List<Buffer> PacketBuffer { get; set; }


            public static void Make(string MatchName, FlexData InputFlexData, Action<MatchResult> onResult = null, Action<Lobby> OnActiveLobby = null)
            {

                Instance.CurrentSession = new Match();
                Instance.CurrentLobby = null;
                Instance.OnActiveLobbyAction = OnActiveLobby;

                JObject jo = new JObject();

                jo["MatchName"] = MatchName;
                if (InputFlexData != null)
                    jo["flexData"] = InputFlexData.ToJObject();

                Request("Match.Make", jo, new Action<ResponseClass>(
                    (ResponseClass res) =>
                    {
                        if (onResult != null)
                        {
                            MatchResult result = MatchResult.Parse(res.result);
                            onResult(result);
                        }
                    }
                ));
            }
            public static void Cancel(Action<CancelledMatchResult> onResult = null)
            {
                Request("Match.Cancel", new Action<ResponseClass>(
                (ResponseClass res) =>
                {
                    if (onResult != null)
                        onResult(CancelledMatchResult.Parse((JObject)res.result["Data"]));
                }));
            }

            public static void History(Action<GameHistoryResult> onResult = null, int page = 1, int perPage = 20)
            {
                History(null, page, perPage);
            }
            public static void History(string MatchName, Action<GameHistoryResult> onResult = null, int page = 1, int perPage = 20)
            {
                JObject input = new JObject();

                input["MatchName"] = MatchName;
                input["Page"] = page;
                input["PerPage"] = perPage;

                Request("Match.History", input,
                    (response) =>
                    {
                        if (onResult != null)
                        {
                            onResult(GameHistoryResult.Parse((JObject)response.result["Data"]));
                        }
                    }
                    );
            }

            public class GameHistoryResult
            {
                public bool Success { get; set; }
                public List<MatchItem> Items { get; set; }
                public int Total { get; set; }

                public static GameHistoryResult Parse(JObject jObject)
                {
                    GameHistoryResult result = new GameHistoryResult();
                    result.Success = (bool)jObject["Success"];
                    result.Items = new List<MatchItem>();

                    foreach (JObject i in (JArray)jObject["Items"])
                    {
                        result.Items.Add(MatchItem.Parse(i));
                    }
                    result.Total = (int)jObject["Total"];

                    return result;
                }
            }

            public class MatchItem
            {
                public string Id { get; set; }
                public string MatchName { get; set; }
                public FlexData ClientFlexData { get; set; }
                public List<Member> Members { get; set; }
                public bool Live { get; set; }
                public DateTime DateTime { get; set; }
                public class Member
                {
                    public AccountInfo Info { get; set; }
                    public FlexData InputFlexData { get; set; }
                    public FlexData ClientFlexData { get; set; }
                    public MemberType Type { get; set; }

                    public static Member Parse(JObject jObject)
                    {
                        Member member = new Member();
                        member.Info = AccountInfo.Parse((JObject)jObject["Info"]);
                        member.InputFlexData = FlexData.Parse((JObject)jObject["InputFlexData"]);
                        member.ClientFlexData = FlexData.Parse((JObject)jObject["ClientFlexData"]);
                        member.Type = (MemberType)(int)jObject["Type"];
                        return member;
                    }
                }

                public static MatchItem Parse(JObject jObject)
                {
                    MatchItem gameMatch = new MatchItem();
                    gameMatch.Id = (string)jObject["Id"];
                    gameMatch.MatchName = (string)jObject["MatchName"];
                    gameMatch.ClientFlexData = FlexData.Parse((JObject)jObject["ClientFlexData"]);
                    gameMatch.Live = (bool)jObject["Live"];
                    gameMatch.DateTime = (DateTime)jObject["DateTime"];

                    gameMatch.Members = new List<Member>();

                    foreach (JObject j in (Array)jObject["Members"])
                    {
                        gameMatch.Members.Add(Member.Parse(j));
                    }
                    return gameMatch;
                }
            }
        }


    }
}
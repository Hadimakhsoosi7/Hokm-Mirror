using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        public static class Friends
        {
            public static int InBoxFriendRequestCount { get; set; }

            public delegate void D_EVENT(Friend friend);
            public delegate void D_GAME_REQUEST_EVENT(GameRequest gameRequest);
            public delegate void D_GAME_REQUEST_EVENT2(GameRequest gameRequest, Friend friend);
            //public static event D_EVENT OnOnlineFriend;
            //public static event D_EVENT OnOfflineFriend;
            public static event D_EVENT OnRemoveFriend;
            public static event D_EVENT OnAddFriend;
            public static event D_EVENT OnUpdateFriend;
            public static event D_EVENT OnFriendRequest;
            public static event D_EVENT OnOnlineFriend;
            public static event D_EVENT OnOfflineFriend;
            // public static event D_EVENT OnUpdateFriend;
            public static event D_GAME_REQUEST_EVENT OnGameRequest;
            public static event D_GAME_REQUEST_EVENT OnCancellGameRequest;
            public static event D_GAME_REQUEST_EVENT2 OnRejectGameRequest;
            public static event D_GAME_REQUEST_EVENT OnGameSessionStart;

            public static List<Friend> Members = new List<Friend>();
            public static List<GameRequest> InboxGameRequests = new List<GameRequest>();

            public static void Search(string SearchText, Action<SearchResult> OnResult, int Page = 1, int PerPage = 30, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["SearchText"] = SearchText;
                Input["Page"] = Page;
                Input["PerPage"] = PerPage;

                Request("Friends.Search", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(SearchResult.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void CreateGameRequest(string AccountId, string MatchName, FlexData InputFlexData, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                CreateGameRequest(new List<string>() { AccountId }, MatchName, InputFlexData, OnResult, CallerObject);
            }
            public static void CreateGameRequest(List<string> AccountIds, string MatchName, FlexData InputFlexData, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                if (AccountIds == null)
                    AccountIds = new List<string>();
                if (InputFlexData == null)
                    InputFlexData = new FlexData();

                JObject Input = new JObject();

                JArray targets = new JArray();
                foreach (var id in AccountIds)
                    targets.Add(id);

                Input["Targets"] = targets;
                Input["MatchName"] = MatchName;
                Input["InputFlexData"] = InputFlexData.ToJObject();

                Request("Friends.CreateGameRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void CencellGameRequest(string RequestId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                InboxGameRequests.RemoveAll(i => i.RequestId == RequestId);
                JObject Input = new JObject();
                Input["RequestId"] = RequestId;

                Request("Friends.CancellGameRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void RejectGameRequest(string RequestId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                InboxGameRequests.RemoveAll(i => i.RequestId == RequestId);
                JObject Input = new JObject();
                Input["RequestId"] = RequestId;

                Request("Friends.RejectGameRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void AcceptGameRequest(string RequestId, FlexData InputFlexData, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                if (InputFlexData == null)
                    InputFlexData = new FlexData();

                JObject Input = new JObject();
                Input["RequestId"] = RequestId;
                Input["InputFlexData"] = InputFlexData.ToJObject();
                Request("Friends.AcceptGameRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }

            public static void SendFriendRequest(string AccountId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Friends.SendFriendRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void CancellFriendRequest(string AccountId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Friends.CancellFriendRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void AcceptFriendRequest(string AccountId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Friends.AcceptFriendRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void RejectFriendRequest(string AccountId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Friends.RejectFriendRequest", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void RemoveFriend(string AccountId, Action<Result> OnResult, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["AccountId"] = AccountId;

                Request("Friends.RemoveFriend", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(Result.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }
            public static void GetInBoxFriendRequests(Action<SearchResult> OnResult, int Page = 1, int PerPage = 30, UnityEngine.Object CallerObject = null)
            {
                JObject Input = new JObject();
                Input["Page"] = Page;
                Input["PerPage"] = PerPage;

                Request("Friends.GetInBoxFriendRequests", Input, (x) =>
                {
                    if (OnResult != null)
                        OnResult(SearchResult.Parse((JObject)x.result["Data"]));

                }, CallerObject);
            }

            public static void ___RAW_PACKET___(string Type, JObject data)
            {

                switch (Type)
                {
                    case "OnFriendRequest":
                        {
                            Friend friend = Friend.Parse(data);

                            if (OnFriendRequest != null)
                                OnFriendRequest(friend);
                        }
                        break;
                    case "OnRemoveFriend":
                        {
                            Friend friend = Friend.Parse(data);

                            Members.RemoveAll(i => i.Info.AccountId == friend.Info.AccountId);
                            if (OnRemoveFriend != null)
                                OnRemoveFriend(friend);
                        }
                        break;
                    case "OnAddFriend":
                        {
                            Friend friend = Friend.Parse(data);

                            Members.Add(friend);

                            if (OnAddFriend != null)
                                OnAddFriend(friend);
                        }
                        break;
                    case "OnUpdateFriend":
                        {
                            Friend friend = Friend.Parse(data);

                            Friend f = Members.Find(i => i.Info.AccountId == friend.Info.AccountId);

                            if (f != null)
                            {
                                bool prevOnline = f.Info.IsOnline;
                                bool newOnline = friend.Info.IsOnline;

                                f.Info = friend.Info;
                                f.ClanInfo = friend.ClanInfo;

                                if (prevOnline != newOnline)
                                {
                                    if (newOnline)
                                    {
                                        if (OnOnlineFriend != null)
                                            OnOnlineFriend(f);
                                    }
                                    else
                                    {
                                        if (OnOfflineFriend != null)
                                            OnOfflineFriend(f);
                                    }
                                }

                                if (OnUpdateFriend != null)
                                    OnUpdateFriend(f);
                            }
                        }
                        break;
                    case "OnGameRequest":
                        {
                            GameRequest request = GameRequest.Parse(data);

                            InboxGameRequests.Add(request);

                            if (OnGameRequest != null)
                                OnGameRequest(request);
                        }
                        break;
                    case "OnCancellGameRequest":
                        {
                            string requestId = (string)data["RequestId"];

                            GameRequest gameRequest = InboxGameRequests.Find(i => i.RequestId == requestId);
                            if (gameRequest != null)
                            {
                                InboxGameRequests.RemoveAll(i => i.RequestId == requestId);
                                if (OnCancellGameRequest != null)
                                    OnCancellGameRequest(gameRequest);
                            }
                        }
                        break;
                    case "OnRejectGameRequest":
                        {
                            string requestId = (string)data["RequestId"];
                            Friend friend = Friend.Parse((JObject)data["From"]);

                            if (friend != null)
                            {
                                Friend f = Members.Find(i => i.Info.AccountId == friend.Info.AccountId);
                                if (f != null)
                                    friend = f;
                            }

                            GameRequest gameRequest = InboxGameRequests.Find(i => i.RequestId == requestId);

                            if (gameRequest != null && friend != null)
                            {
                                if (OnRejectGameRequest != null)
                                    OnRejectGameRequest(gameRequest, friend);
                            }
                        }
                        break;
                    case "OnGameSessionStart":
                        {
                            string requestId = (string)data["RequestId"];

                            GameRequest gameRequest = InboxGameRequests.Find(i => i.RequestId == requestId);
                            if (gameRequest != null)
                            {
                                InboxGameRequests.RemoveAll(i => i.RequestId == requestId);

                                Instance.CurrentSession.Id = (string)data["GameSession"]["Id"];
                                Instance.CurrentSession.IdHash = Util.CalculateHash(Instance.CurrentSession.Id);
                                Instance.CurrentSession.Config = MatchConfig.Parse((JObject)data["GameSession"]["Config"]);
                                HasGameSession = true;

                                if (OnGameSessionStart != null)
                                    OnGameSessionStart(gameRequest);
                            }
                        }
                        break;

                    case "UpdateInboxRequestFriendBage":
                        {
                            int bage = (int)data["count"];

                            InBoxFriendRequestCount = bage;
                        }
                        break;
                }
            }

            public class Result
            {
                public Status status { get; set; }
                public string ErrorCode { get; set; }

                public enum Status
                {
                    Successful = 0,
                    Error = 1,
                }

                public static Result Parse(JObject jObject)
                {
                    Result result = new Result();

                    result.status = (Status)(int)jObject["Status"];
                    result.ErrorCode = (string)jObject["Error"];
                    return result;
                }
            }

            public class SearchResult
            {
                public Status status { get; set; }

                public List<Row> Items { get; set; }

                public class Row
                {
                    public FriendState State { get; set; }
                    public AccountInfo Info { get; set; }
                    public ClanInfo ClanInfo { get; set; }

                    public static Row Parse(JObject jObject)
                    {
                        Row r = new Row();

                        if (Enum.TryParse<FriendState>((string)jObject["State"], out FriendState friendState))
                            r.State = friendState;
                        else
                            r.State = FriendState.NotRelate;

                        if (jObject["Info"].HasValues)
                            r.Info = AccountInfo.Parse((JObject)jObject["Info"]);

                        if (jObject["ClanInfo"].HasValues)
                            r.ClanInfo = ClanInfo.Parse((JObject)jObject["ClanInfo"]);

                        return r;
                    }
                }

                public enum Status
                {
                    Successful = 0,
                    Error = 1
                }

                public static SearchResult Parse(JObject jObject)
                {
                    SearchResult result = new SearchResult();

                    result.status = (Status)(int)jObject["Status"];

                    result.Items = new List<Row>();

                    foreach (JObject i in (JArray)jObject["Items"])
                        result.Items.Add(Row.Parse(i));


                    return result;
                }
            }

            public class Friend
            {
                public AccountInfo Info { get; set; }
                public ClanInfo ClanInfo { get; set; }

                public static Friend Parse(JObject jObject)
                {
                    Friend f = new Friend();


                    if (jObject["Info"].HasValues)
                        f.Info = AccountInfo.Parse((JObject)jObject["Info"]);

                    if (jObject["ClanInfo"].HasValues)
                        f.ClanInfo = ClanInfo.Parse((JObject)jObject["ClanInfo"]);

                    return f;
                }
            }

            public class GameRequest
            {
                public string RequestId { get; set; }
                public string FromAccountId { get; set; }
                public string FromNickname { get; set; }
                public Lobby Lobby { get; set; }

                public static GameRequest Parse(JObject data)
                {
                    GameRequest gameRequest = new GameRequest();
                    gameRequest.FromAccountId = (string)data["FromAccountId"];
                    gameRequest.FromNickname = (string)data["FromNickname"];
                    gameRequest.RequestId = (string)data["RequestId"];
                    gameRequest.Lobby = Lobby.Parse((JObject)data["Lobby"]);

                    return gameRequest;
                }
            }
        }
        public enum FriendState
        {
            Requested = 0,
            Accepted = 1,
            Rejected = 2,
            NotRelate = 3,
            RequestPending = 4,
        }
    }
}
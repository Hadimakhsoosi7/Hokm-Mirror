$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$session = Join-Path $root 'Assets/_Scripts/HokmGameSession'
$server = Join-Path $root 'ServerUpdates'

function Get-SessionMethod([string]$file, [string]$name) {
    $source = Get-Content (Join-Path $session "HokmGameSession.$file.cs") -Raw
    $method = [regex]::Match($source, "(?ms)^    private \w+ " + $name + "\(.*?^    }")
    if (!$method.Success) { throw "Missing $name" }
    return $method.Value
}

# Use the actual server scripts with in-memory stand-ins for the Tetra host.
$code = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Tetra;
using Mathf = System.Math;

public class RPCAttribute : Attribute {}
public class RPCResponse
{
    public FlexData Last;
    public void Echo(object value) { Last = value as FlexData; }
}
public class FlexData
{
    readonly Dictionary<string, FlexData> fields = new Dictionary<string, FlexData>();
    public bool Exist(string key) => fields.ContainsKey(key);
    public FlexData this[string name] {
        get { if (!Exist(name)) fields[name] = new FlexData(); return fields[name]; }
    }
    int? i;
    bool? b;
    public string asString;
    public int asInt { get => i ?? 0; set => i = value; }
    public int asIntDef(int d) => i ?? d;
    public bool asBool { get => b ?? false; set => b = value; }
    public bool asBoolDef(bool d) => b ?? d;
    public string asStringDef(string d) => asString ?? d;
}
public class User
{
    public double Version = 1.83;
    public string UniqueId, Id = "test";
    public FlexData ClientFlexData = new FlexData(), ProfileFlexData = new FlexData();
    public void SetBotSample(string s, double m, FlexData f) {}
    public void Analytics(string name, int amount, string type) {}
    public User GetEntity(string name, string group) => this;
    public object Invoke(string method, object[] args) =>
        typeof(EntityCode).GetMethod(method).Invoke(new EntityCode(), args);
}
public enum TMatchType { BotAndPlayer }
public class RuntimeMatchData
{
    public FlexData InputFlexData = new FlexData();
    public TMatchType MatchType;
    public int EnoughMMRDiff, MMRBlendTime, MMR, ThresholdTimeout;
    public string Key;
}
public class Lobby
{
    public List<Seat> Members = new List<Seat>();
    public int PlayersCapacity = 4, AvgMMR;
    public string BotSampleName;
}
public class Seat { public User User; public RuntimeMatchData MatchData = new RuntimeMatchData(); }
public class GameSession
{
    public FlexData ClientFlexData = new FlexData();
    public string Id = "test";
    public List<SessionMember> Memebers = new List<SessionMember>();
}
namespace Tetra {
    public enum MemberType { Player, Bot }
    public static class TetraServer { public static bool IsOnline = true; }
}
public class SessionMember
{
    public int PlayerId;
    public bool Left, Giveup;
    public User User;
    public MemberType Type;
    public FlexData InputFlexData;
    public FlexData MatchMakeInputFlexData => InputFlexData;
}
public class TVPublish { public string TvTag; public bool SaveFlag; }
public class BotQuery { public double minMMR, maxMMR; }
public static class Debug
{
    public static int Reports;
    public static void Log(string message)
    {
        if (!message.StartsWith("[Desync]")) throw new Exception(message);
        Reports++;
    }
    public static void LogError(string message) { throw new Exception(message); }
}

public class FriendlyTests
{
    const int PLAYER_COUNT = 4;
    int _myPlayerIndex = 0;
    List<SessionMember> Members;
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }
    static void CheckVersions(EntityCode entity, MatchCode match, RPCResponse rpc)
    {
        var old = new User { UniqueId = "old", Version = 1.82 };
        var guest = new User { UniqueId = "oldGuest", Version = 1.81 };
        var modern = new User { UniqueId = "new", Version = 1.83 };
        entity.CreateFriendlyRoom(rpc, old);
        Check(!rpc.Last["success"].asBool && old.ClientFlexData["FriendlyRoom"]["FreeRoomsCreated"].asInt == 0,
            "Rejected RPC must not consume a free room");
        entity.GenerateRoomCode(rpc, modern, 5);
        Check(!rpc.Last["success"].asBool, "1.83 cannot create a legacy room");
        entity.GenerateRoomCode(rpc, old, 0);
        string legacyCode = rpc.Last["roomCode"].asString;
        Check(rpc.Last["success"].asBool && rpc.Last["handsCount"].asInt == 5, "Legacy default");
        entity.CreateFriendlyRoom(rpc, modern);
        string newCode = rpc.Last["roomCode"].asString;
        Check(rpc.Last["handsCount"].asInt == 1, "1.83 default");
        entity.ReadFriendlyRoom(rpc, old, newCode);
        Check(!rpc.Last["success"].asBool, "1.82 cannot read the new lobby");
        entity.ValidateRoomCode(rpc, modern, legacyCode);
        Check(!rpc.Last["success"].asBool, "1.83 cannot validate a legacy invitation");
        entity.SaveActiveRoomCode(rpc, old, newCode, true);
        Check(!rpc.Last["success"].asBool, "Cannot resume across versions");
        old.Version = 1.83;
        entity.GetActiveRoomCode(rpc, old);
        Check(rpc.Last["roomCode"].asString == "", "Hide previous room after upgrade");
        old.Version = 1.82;
        foreach (var version in new[] { 1.80, 1.82, 1.83, 1.84, 2.0 })
        {
            bool enabled = version >= 1.83;
            string versionText = version.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            Check(MatchmakingManager.SupportsTeamLobby(versionText) == enabled, "Client gate " + versionText);
            var user = new User { Version = version, UniqueId = "test" };
            foreach (bool requested in new[] { false, true })
            {
                var data = new RuntimeMatchData();
                var input = data.InputFlexData;
                string code = requested ? newCode : legacyCode;
                input["RoomCode"].asString = code;
                input["FriendlyV2"].asBool = requested;
                match.OnUserStartMatching(user, data);
                Check(input["FriendlyV2"].asBool == enabled, "Ignore client override");
                Check(input["WinsNeeded"].asInt == (enabled ? 1 : 5), "Match default");
                Check(data.Key == (enabled ? "FriendlyV2_" : "FriendlyRoom_") + code, "Separate keys");
                Check(match.CanEnterToLobby(user, data, new Lobby()) == (requested == enabled), "Version admission");
            }
        }
        var lobby = new Lobby();
        foreach (var user in new[] { old, guest })
        {
            var seat = new Seat { User = user };
            seat.MatchData.InputFlexData["RoomCode"].asString = legacyCode;
            match.OnUserStartMatching(user, seat.MatchData);
            Check(match.CanEnterToLobby(user, seat.MatchData, lobby), "Legacy admission");
            lobby.Members.Add(seat);
            match.OnUserEnterLobby(user, seat.MatchData, lobby);
        }
        match.OnLobbyMessage(lobby, old, "SYNC_HANDS_7");
        match.OnLobbyMessage(lobby, old, "PLAY_WITH_BOT");
        Check(lobby.Members.All(m => m.MatchData.InputFlexData["WinsNeeded"].asInt == 7 &&
            m.MatchData.ThresholdTimeout == 1), "Legacy start and sync");
        var report = new FlexData();
        report["SessionId"].asString = "legacy";
        report["Round"].asInt = 1;
        report["Hash"].asString = "00000001";
        var economy = new EconomyCode();
        economy.ReportRoundHash(rpc, old, report);
        report["Hash"].asString = "00000002";
        economy.ReportRoundHash(rpc, modern, report);
        Check(Debug.Reports == 0, "Ignore reports from old clients");
        Console.WriteLine("Version gates and legacy match passed.");
    }
    static void CheckVoice(EntityCode entity, MatchCode match, RPCResponse rpc)
    {
        for (int mask = 0; mask < 16; mask++)
        {
            var lobby = new Lobby();
            var users = Enumerable.Range(0, 4).Select(i => new User {
                UniqueId = "voice" + i, Version = (mask & (1 << i)) != 0 ? 1.84 : 1.83 }).ToList();
            var host = users[0];
            bool hostHasVoice = host.Version >= 1.84;
            entity.CreateFriendlyRoom(rpc, host);
            string code = rpc.Last["roomCode"].asString;
            foreach (var user in users)
            {
                var seat = new Seat { User = user };
                seat.MatchData.InputFlexData["RoomCode"].asString = code;
                match.OnUserStartMatching(user, seat.MatchData);
                Check(match.CanEnterToLobby(user, seat.MatchData, lobby), "1.83 and 1.84 share a table");
                lobby.Members.Add(seat);
                match.OnUserEnterLobby(user, seat.MatchData, lobby);
            }
            entity.ReadFriendlyRoom(rpc, host, code);
            int revision = rpc.Last["revision"].asInt;
            entity.SetFriendlyVoice(rpc, host, code, revision, true);
            Check(!rpc.Last["success"].asBool && rpc.Last["error"].asStringDef("") == (hostHasVoice ? "PremiumRequired" : ""),
                "Voice needs 1.84 and premium");
            host.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 1;
            entity.SetFriendlyVoice(rpc, host, code, revision, true);
            Check(rpc.Last["success"].asBool == hostHasVoice, "Voice version gate");
            string voice = rpc.Last["voiceRoom"].asStringDef("");
            Check((voice != "") == hostHasVoice, "Voice room");
            foreach (var user in users)
            {
                bool allowed = hostHasVoice && user.Version >= 1.84;
                entity.ReadFriendlyRoom(rpc, user, code);
                revision = rpc.Last["revision"].asInt;
                Check(rpc.Last["success"].asBool, "Read mixed room");
                Check(rpc.Last.Exist("voiceRoom") == (user.Version >= 1.84), "Hide voice from 1.83");
                Check(entity.CanJoinFriendlyVoice(user, voice) == allowed, "Voice token gate");
            }
            Check(!entity.CanJoinFriendlyVoice(new User { UniqueId = "stranger", Version = 1.84 }, voice), "Outsider token");
            match.OnLobbyMessage(lobby, host, "START_ROOM_" + revision);
            Check(lobby.PlayersCapacity == 4, "Mixed start");
            var session = new GameSession();
            foreach (var seat in lobby.Members)
            {
                Check(seat.MatchData.InputFlexData["FriendlyVoiceRoom"].asString == (seat.User.Version >= 1.84 ? voice : ""),
                    "Session voice room");
                Check(seat.MatchData.InputFlexData["FriendlyHost"].asInt == (seat.User == host ? 1 : 0), "Session host");
                session.Memebers.Add(new SessionMember { User = seat.User, InputFlexData = seat.MatchData.InputFlexData });
            }
            // The session order must not matter: a 1.83 player may come first.
            session.Memebers.Reverse();
            match.OnSessionStart(session);
            foreach (var user in users)
                Check(entity.CanJoinFriendlyVoice(user, voice) == (hostHasVoice && user.Version >= 1.84), "Voice during match");
            match.OnFinishedGame(session);
            Check(users.All(user => !entity.CanJoinFriendlyVoice(user, voice)), "Voice closes with the match");
        }
        Console.WriteLine("16 mixed 1.83/1.84 voice tables passed.");
    }
    public static void Run()
    {
        var entity = new EntityCode();
        var match = new MatchCode();
        var rpc = new RPCResponse();
        CheckVersions(entity, match, rpc);
        CheckVoice(entity, match, rpc);
        for (int count = 1; count <= 4; count++)
        {
            var lobby = new Lobby();
            var host = new User { UniqueId = "host" };
            entity.CreateFriendlyRoom(rpc, host);
            string code = rpc.Last["roomCode"].asString;
            Check(rpc.Last["handsCount"].asInt == 1, "Default target");
            entity.ValidateRoomCode(rpc, host, code);
            Check(!rpc.Last["success"].asBool, "Legacy isolation");
            int revision = 0;
            for (int i = 0; i < count; i++)
            {
                var user = i == 0 ? host : new User { UniqueId = "guest" + i };
                var seat = new Seat { User = user };
                var data = seat.MatchData;
                data.InputFlexData["RoomCode"].asString = code;
                match.OnUserStartMatching(user, data);
                Check(match.CanEnterToLobby(user, data, lobby), "Admission");
                lobby.Members.Add(seat);
                match.OnUserEnterLobby(user, data, lobby);
                entity.ReadFriendlyRoom(rpc, user, code);
                revision = rpc.Last["revision"].asInt;
                if (i == 0)
                {
                    foreach (int hands in new[] { 3, 5, 1, 7 })
                    {
                        entity.EditFriendlyRoom(rpc, host, code, revision++, hands, -1, -1);
                        Check(rpc.Last["success"].asBool && rpc.Last["handsCount"].asInt == hands, "Set hands");
                    }
                }
                else
                {
                    Check(rpc.Last["handsCount"].asInt == 7, "Late join target");
                    entity.EditFriendlyRoom(rpc, user, code, revision, 1, 0, 1);
                    Check(!rpc.Last["success"].asBool, "Guest cannot swap");
                    match.OnLobbyMessage(lobby, user, "START_ROOM_" + revision);
                    Check(data.ThresholdTimeout == 3600, "Guest cannot start");
                }
            }
            if (count == 4)
            {
                var last = lobby.Members[3];
                Check(!match.CanEnterToLobby(host, last.MatchData, lobby), "Capacity");
                match.OnUserExitLobby(last.User, last.MatchData, lobby);
                match.OnUserEnterLobby(last.User, last.MatchData, lobby);
                entity.ReadFriendlyRoom(rpc, last.User, code);
                revision = rpc.Last["revision"].asInt;
            }
            entity.EditFriendlyRoom(rpc, host, code, revision, 2, -1, -1);
            Check(!rpc.Last["success"].asBool, "Invalid target");
            entity.EditFriendlyRoom(rpc, host, code, revision++, 7, 0, 3);
            Check(rpc.Last["success"].asBool, "Host swap");
            entity.EditFriendlyRoom(rpc, host, code, revision - 1, 7, 0, 3);
            Check(!rpc.Last["success"].asBool, "Stale edit");
            entity.EditFriendlyRoom(rpc, host, code, revision++, 7, 1, 2);
            Check(rpc.Last["success"].asBool && rpc.Last["hostSeat"].asInt == 3, "Team swap");
            match.OnLobbyMessage(lobby, host, "START_ROOM_" + (revision - 1));
            Check(lobby.PlayersCapacity == 5, "Stale start");
            match.OnLobbyMessage(lobby, host, "START_ROOM_" + revision);
            match.OnLobbyMessage(lobby, host, "START_ROOM_" + revision);
            Check(lobby.PlayersCapacity == 4, "Idempotent start");
            entity.EditFriendlyRoom(rpc, host, code, revision, 1, -1, -1);
            Check(!rpc.Last["success"].asBool, "Frozen target");
            var session = new GameSession();
            for (int i = 0; i < 4; i++)
            {
                var m = new SessionMember { PlayerId = i };
                if (i < count)
                {
                    var seat = lobby.Members[i];
                    m.User = seat.User;
                    m.InputFlexData = seat.MatchData.InputFlexData;
                    Check(seat.MatchData.ThresholdTimeout == 1 && m.InputFlexData["WinsNeeded"].asInt == 7, "Session settings");
                }
                else m.Type = MemberType.Bot;
                session.Memebers.Add(m);
            }
            match.OnSessionStart(session);
            entity.ReadFriendlyRoom(rpc, host, code);
            Check(rpc.Last["started"].asBool, "Room closure");
            entity.GetActiveRoomCode(rpc, host);
            Check(rpc.Last["roomCode"].asString == "", "No resume after start");
            string expected = null;
            foreach (var order in Permutations(new[] { 0, 1, 2, 3 }))
            {
                var client = new FriendlyTests { Members = order.Select(i => session.Memebers[i]).ToList() };
                client.RestoreFriendlySeats();
                string layout = string.Join(",", client.Members.Select(m => m.PlayerId));
                if (expected == null) expected = layout;
                Check(layout == expected && client._myPlayerIndex == -1, "Reconnect layout");
                for (int i = 0; i < count; i++) Check(client.Members[3-i].PlayerId == i, "Correct team");
            }
        }
        var owner = new User { UniqueId = "owner" };
        var early = new User { UniqueId = "early" };
        entity.CreateFriendlyRoom(rpc, owner);
        string invite = rpc.Last["roomCode"].asString;
        Check(entity.EnterFriendly(early, invite, "guest-token") == 1, "Early chat invitation");
        Check(entity.EnterFriendly(owner, invite, "host-token") == 0, "Reserved host seat");
        entity.ReadFriendlyRoom(rpc, owner, invite);
        int rev = rpc.Last["revision"].asInt;
        Check(entity.BeginFriendly(owner, invite, rev, "host-token") == null, "Reject incomplete roster");
        Check(entity.BeginFriendly(owner, invite, rev, "guest-token,host-token") != null, "Lock room");
        entity.DestroyRoom(rpc, owner, invite);
        Check(!rpc.Last["success"].asBool, "Do not destroy a starting room");
        entity.FinishFriendlyStart(owner, invite, false);
        entity.ReadFriendlyRoom(rpc, owner, invite);
        Check(!rpc.Last["starting"].asBool && rpc.Last["revision"].asInt > rev, "Unlock failed start");
        entity.DestroyRoom(rpc, owner, invite);
        Check(rpc.Last["success"].asBool, "Close lobby");
        var economy = new EconomyCode();
        var report = new FlexData();
        report["SessionId"].asString = "match";
        report["Round"].asInt = 1;
        report["Hash"].asString = "00000001";
        economy.ReportRoundHash(rpc, new User { UniqueId = "a" }, report);
        report["Hash"].asString = "00000002";
        foreach (var id in new [] { "a", "b", "c" })
            economy.ReportRoundHash(rpc, new User { UniqueId = id }, report);
        Check(Debug.Reports == 1, "Desync detection");
        Console.WriteLine("Friendly server and 96 roster permutations passed.");
    }
    static IEnumerable<int[]> Permutations(int[] values)
    {
        if (values.Length == 0) yield return values;
        foreach (int n in values)
            foreach (var tail in Permutations(values.Where(x => x != n).ToArray()))
                yield return new[] { n }.Concat(tail).ToArray();
    }
'@
$code += Get-SessionMethod 'Rounds' 'RestoreFriendlySeats'
$code += "}`n"
$code += @'
public class ProxyProbe {
 enum TimerType { PlayingCard, ChoosingTrump, Bidding, ExchangingKitty, LiarsTurn }
 enum GamePhase { Playing, ChoosingTrump, Bidding, LiarsPlaying }
 const int PLAYER_COUNT=4;
 const float remoteTimeoutTakeoverDelay=6f, DeltaTime=1f;
 const float CardRecoveryInterval=3f;
 float Time=1f;
 float BufferedSessionDelay=0f;
 IEnumerator IEWaitUnScaled(float delay) { while (delay > 0) { yield return true; delay -= DeltaTime; } }
 static class TurnTimerManager {
     public const float ExpiryGraceSeconds = 1f;
     public static readonly Clock I = new Clock();
     public class Clock { public float DeadlineGameTime = 0f; }
 }
 int MyPlayerIndex, currentTurnIndex=3, currentTurnToken=1, gameplayTimerContextSequence=2, hakemIndex=3;
 int[] consecutiveMissedTurnCounts; bool[] timedOutActionPending;
 int localMissedTurnsCount, maxMissedTurnsBeforeAfk=3;
 bool IsCatchingUp=false, IsKittyExchangeOpen=false;
 GamePhase currentPhase=GamePhase.Playing;
 bool[] hasGivenUp=new bool[4], bot=new bool[4];
 List<SessionMember> Members = Enumerable.Range(0,4).Select(i => new SessionMember()).ToList();
 bool IsLoading, pendingCard, IsTutorial = false;
 bool IsSessionPlayback => IsLoading;
 int pendingRetries;
 bool RetryPendingLocalCardAction(string reason) {
     if (!pendingCard) return false;
     pendingRetries++;
     return true;
 }
 bool IsBot(int i)=>bot[i];
 static class GameLog { public static void LogWarning(string s) {} }
 static class AnalyticsManager { public static void Track(params object[] args) {} }
 int sent=0;
 void TryProxyResolveTimedOutAction(TimerType type,int i,int count){sent++;}
 void NetCall(string s,int i,bool b){sent++;}
 IEnumerator pending;
 void IECall(IEnumerator i){pending=i; i.MoveNext();}
 void Tick() { Time += DeltaTime; pending.MoveNext(); }
 void FinishTakeover()
 {
     for (int tick = 0; tick < 10; tick++)
     {
         Time += DeltaTime;
         if (!pending.MoveNext()) return;
     }
     throw new Exception("Takeover did not finish");
 }

 static void CheckUnevenReplay()
 {
     var a = new ProxyProbe { MyPlayerIndex = 0 };
     var b = new ProxyProbe { MyPlayerIndex = 1 };
     foreach (var p in new[] { a, b })
     {
         p.Members[2].Type = p.Members[3].Type = MemberType.Bot;
         p.bot[2] = p.bot[3] = true;
         p.IECall(p.IE_RecoverExpiredCardTurn(3, 2, 1, 1));
     }
     for (int tick = 1; tick <= 30; tick++)
     {
         int before = a.sent + b.sent;
         b.IsCatchingUp = tick <= 3;
         a.Tick();
         b.Tick();
         int expected = tick >= 9 && tick % 3 == 0 ? 1 : 0;
         if (a.sent + b.sent - before != expected)
             throw new Exception("Recovery senders diverged at tick " + tick);
     }
     var late = new ProxyProbe { MyPlayerIndex = 0, Time = 20f };
     late.Members[1].Left = late.Members[2].Left = late.Members[3].Left = true;
     late.ScheduleRemoteTimeoutTakeover(TimerType.PlayingCard, 3, 2, 1, late.RegisterTimedOutAction(3));
     if (late.pending.MoveNext() || late.sent != 0) throw new Exception("Replayed takeover");
     late.IECall(late.IE_RecoverExpiredCardTurn(3, 2, 1, 1));
     late.Tick();
     if (late.sent != 0) throw new Exception("Replayed recovery");
     late.Tick();
     if (late.sent != 1) throw new Exception("Missing first live retry after reconnect");
     var queued = new ProxyProbe { MyPlayerIndex = 1, BufferedSessionDelay = 1f };
     queued.IECall(queued.IE_RecoverExpiredCardTurn(3, 2, 1, 1));
     for (int tick = 0; tick < 9; tick++) queued.Tick();
     if (!(queued.pending.Current is IEnumerator wait) || !wait.MoveNext())
         throw new Exception("Recovery did not wait for buffered packets");
     queued.currentTurnToken++;
     if (wait.MoveNext() || queued.pending.MoveNext() || queued.sent != 0)
         throw new Exception("Buffered card did not cancel recovery");
     Console.WriteLine("Uneven replay and late reconnect passed.");
 }

 static void CheckRecovery()
 {
     // Drop the original play, proxy fallback and subsequent retries. Each live
     // client must get a chance even if the primary proxy never disconnects.
     for (int humans = 1; humans < 16; humans++)
     for (int owner = 0; owner < 4; owner++)
     {
         var clients = new List<ProxyProbe>();
         for (int i = 0; i < 4; i++)
         {
             if ((humans & (1 << i)) == 0) continue;
             var p = new ProxyProbe { MyPlayerIndex = i, currentTurnIndex = owner };
             for (int j = 0; j < 4; j++)
                 if ((humans & (1 << j)) == 0) { p.bot[j] = true; p.Members[j].Type = MemberType.Bot; }
             p.IECall(p.IE_RecoverExpiredCardTurn(owner, 2, 1, p.RegisterTimedOutAction(owner)));
             clients.Add(p);
         }
         for (int tick = 1; tick <= 18; tick++)
         {
             foreach (var p in clients) p.Tick();
             if (clients.Sum(p => p.sent) != Math.Max(0, (tick - 6) / 3))
                 throw new Exception("Premature, duplicate or missing recovery");
         }
         foreach (var p in clients)
         {
             if (p.sent == 0 || p.consecutiveMissedTurnCounts[owner] != 1) throw new Exception("Rotation or AFK count");
             p.currentTurnToken++;
             if (p.pending.MoveNext()) throw new Exception("Retry survived turn advance");
         }
     }
     var local = new ProxyProbe { MyPlayerIndex = 3, pendingCard = true };
     local.Members[0].Left = true;
     local.Members[1].Giveup = true;
     local.hasGivenUp[2] = true;
     local.bot[3] = true;
     local.IECall(local.IE_RecoverExpiredCardTurn(3, 2, 1, 3));
     for (int tick = 0; tick < 33; tick++)
     {
         local.IsCatchingUp = tick < 10;
         local.IsLoading = tick >= 10 && tick < 20;
         TetraServer.IsOnline = tick < 20 || tick >= 30;
         local.Tick();
     }
     if (local.sent != 0 || local.pendingRetries != 1) throw new Exception("Pending play or replay guard");
     local.gameplayTimerContextSequence++;
     if (local.pending.MoveNext()) throw new Exception("Retry survived timer replacement");
     Console.WriteLine("60 expired card turn combinations and replay guards passed.");
 }

 public static void Check()
 {
     CheckUnevenReplay();
     CheckRecovery();
     int cases = 0;
     for (int target = 0; target < 4; target++)
     for (int before = 1; before < 16; before++)
     for (int after = 1; after < 16; after++)
     {
         if (((before | after) & (1 << target)) != 0 || (after & before) != after) continue;
         int attempts = 0;
         for (int i = 0; i < 4; i++)
         {
             if ((after & (1 << i)) == 0) continue;
             var p = new ProxyProbe { MyPlayerIndex = i, currentTurnIndex = target };
             for (int j = 0; j < 4; j++) p.bot[j] = j != target && (before & (1 << j)) == 0;
             p.ScheduleRemoteTimeoutTakeover(TimerType.PlayingCard, target, 2, 1, p.RegisterTimedOutAction(target));
             for (int j = 0; j < 4; j++) p.bot[j] = j != target && (after & (1 << j)) == 0;
             if (p.pending != null) p.FinishTakeover();
             attempts += p.sent;
         }
         if (attempts != 1) throw new Exception("Missing or duplicate fallback");
         cases++;
     }
     Console.WriteLine(cases + " timeout handoffs passed.");
     foreach (bool advance in new[] { false, true })
     {
         var p = new ProxyProbe { MyPlayerIndex = 0 };
         p.bot[3] = true;
         p.ScheduleRemoteTimeoutTakeover(TimerType.PlayingCard, 3, 2, 1, p.RegisterTimedOutAction(3));
         if (advance) p.currentTurnToken++;
         p.FinishTakeover();
         if (p.sent != (advance ? 0 : 1)) throw new Exception("Stale or missing bot fallback");
     }
 }
'@
foreach ($name in 'AmIProxyForPlayer','IsTimedOutStateCurrent','RegisterTimedOutAction','IsSameMissedTurnCount',
    'EnsureMissedTurnTracking','ScheduleRemoteTimeoutTakeover','IE_TryRemoteTimeoutTakeover',
    'IE_RecoverExpiredCardTurn','GetCardRecoverySender','CardTakeoverTime') {
    $code += "`n" + (Get-SessionMethod 'Timer' $name)
}
$code += "}`n"
$network = Get-Content (Join-Path $root 'Assets/_Scripts/Network/MatchmakingManager.cs') -Raw
$versionMethod = [regex]::Match($network, '(?ms)^    internal static bool SupportsTeamLobby\(.*?^    }').Value
$code += "static class MatchmakingManager { public static bool UsesTeamLobby = true; " + $versionMethod + " }"
$code += Get-Content (Join-Path $server 'Matchmaking/FriendlyMatch.cs') -Raw
$code += Get-Content (Join-Path $server 'Entities/Manager/FriendlyMatch/FriendlyMatch.cs') -Raw
$code += (Get-Content (Join-Path $server 'Entities/Manager/MatchEconomy/MatchEconomy.cs') -Raw).Replace('class EntityCode', 'class EconomyCode')
$references = (Get-ChildItem (Join-Path $PSHOME 'ref/*.dll')).FullName + [Newtonsoft.Json.Linq.JObject].Assembly.Location
Add-Type -TypeDefinition $code -ReferencedAssemblies $references -CompilerOptions "/nowarn:1701"
[FriendlyTests]::Run()
[ProxyProbe]::Check()

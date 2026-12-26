$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$sessionSource = Get-Content (Join-Path $root 'Assets/_Scripts/HokmGameSession/HokmGameSession.Intro.cs') -Raw
$uiSource = Get-Content (Join-Path $root 'Assets/_Scripts/HokmUIManager/MatchIntroUI.cs') -Raw
$rounds = Get-Content (Join-Path $root 'Assets/_Scripts/HokmGameSession/HokmGameSession.Rounds.cs') -Raw
$liars = Get-Content (Join-Path $root 'Assets/_Scripts/HokmGameSession/HokmGameSession.Liars.cs') -Raw
$network = Get-Content (Join-Path $root 'Assets/_Scripts/Network/MatchmakingManager.cs') -Raw
$tableUi = Get-Content (Join-Path $root 'Assets/_Scripts/UI/HokmUIManager.cs') -Raw
$scene = Get-Content (Join-Path $root 'Assets/_Scenes/GameScene - Copy.unity') -Raw
$introRoot = [regex]::Match($scene, '(?ms)^--- !u!1 &1406548833\r?\n.*?(?=^--- !u!|\z)').Value
if (!$introRoot -or
    $tableUi -notmatch '(?s)private void Awake\(\).*?matchIntro\.gameObject\.SetActive\(true\)' -or
    $scene -notmatch 'matchIntro: \{fileID: 1406548837\}') {
    throw 'Intro root must exist and be reactivated by the always-active table UI.'
}
Write-Output 'Scene activation and table UI intro reference passed.'
$audioSource = [regex]::Match($scene, '(?ms)^--- !u!82 &1448175349\r?\n.*?(?=^--- !u!|\z)').Value
if ($scene -notmatch 'introAudioSource: \{fileID: 1448175349\}' -or
    $scene -notmatch 'gameplayIntroSFX: \{fileID: 8300000, guid: 8944f4a4cd71cb8418f9f49e9cb17d8c, type: 3\}' -or
    $audioSource -notmatch 'm_PlayOnAwake: 0' -or
    $audioSource -notmatch 'm_Resource: \{fileID: 8300000, guid: 8944f4a4cd71cb8418f9f49e9cb17d8c, type: 3\}') {
    throw 'Intro audio must reference the existing source and correct clip, without autoplay.'
}
if ($introRoot -notmatch 'component: \{fileID: 1406548839\}' -or
    $introRoot -notmatch 'component: \{fileID: 1406548840\}' -or
    $scene -notmatch '(?s)--- !u!223 &1406548839\r?\nCanvas:.*?m_GameObject: \{fileID: 1406548833\}') {
    throw 'Intro must have its own Canvas and GraphicRaycaster to isolate UI rebuilding.'
}
if ($rounds -notmatch 'PrepareMatchIntro\(\);\s+IECall\(IsLiarsMode' -or
    $rounds -notmatch 'yield return IE_WaitForOpeningDeal\(0.3f\)' -or
    $liars -notmatch 'yield return IE_WaitForOpeningDeal\(LiarsMatchStartDelay\)' -or
    ([regex]::Matches($network, 'inputFlexData\[HokmGameSession.MatchIntroVersionInputKey\]').Count -ne 2)) {
    throw 'Missing normal/friendly matchmaking or opening-deal integration.'
}
$seatMapping = [regex]::Match($tableUi, '    public int ToPlayerIndex\(int seatIndex\) =>[^\r\n]+').Value
if (!$seatMapping) { throw 'Missing actual seat mapping.' }
$nicknameMethod = [regex]::Match($tableUi, '(?ms)^    public string GetPlayerNickname\(int playerIndex\).*?^    }').Value
if (!$nicknameMethod) { throw 'Missing actual nickname resolution.' }

# Compile the production intro code with small stand-ins for Unity and the network transport.
$code = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Tetra;
using Tetra.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine {
 public static class Time { public static float unscaledTime; }
 public class Object {}
 public class MonoBehaviour : Object {
  public Dictionary<Type, object> Components = new Dictionary<Type, object>();
  public T GetComponent<T>() where T:class => Components.TryGetValue(typeof(T), out var x) ? x as T : null;
 }
 public class GameObject : Object { public bool activeSelf=true; public void SetActive(bool value) { activeSelf=value; } }
 public class Sprite : Object { public int Id; }
 public class CanvasGroup : Object { public float alpha=1; public bool interactable=true, blocksRaycasts=true; }
 public class Canvas : Object {}
 public enum AnimatorUpdateMode { Normal, Fixed, UnscaledTime }
 public class Animator : Object {
  public float speed=1, Normalized; public int State, PlayCalls, UpdateCalls; public bool isActiveAndEnabled=true;
  public AnimatorUpdateMode updateMode;
  public static int StringToHash(string name) => name.GetHashCode();
  public void Play(int state,int layer,float normalized) { State=state; Normalized=normalized; PlayCalls++; }
  public void Update(float dt) { UpdateCalls++; }
  public void RenderFrame(float dt) { Normalized+=dt*speed/2.3f; }
 }
 public class AnimationClip : Object { public float length=2.3f; }
 public class AudioClip : Object { public float length=3f; public int Loads; public bool LoadAudioData() { Loads++; return true; } }
 public class AudioSource : Object {
  public AudioClip clip; public bool playOnAwake=true, loop=true, isActiveAndEnabled=true, isPlaying;
  public float time; public int Plays, Stops;
  public void Play() { Plays++; isPlaying=true; }
  public void Stop() { Stops++; isPlaying=false; }
 }
 public static class Mathf {
  public static float Max(float x,float y) => Math.Max(x,y);
  public static float Abs(float x) => Math.Abs(x);
  public static float Clamp01(float x) => Math.Max(0,Math.Min(1,x));
 }
 public static class Debug { public static void LogWarning(string message,Object context) {} }
 public class SerializeField : Attribute {}
 public class HeaderAttribute : Attribute { public HeaderAttribute(string name) {} }
 public class TooltipAttribute : Attribute { public TooltipAttribute(string name) {} }
 public class DefaultExecutionOrderAttribute : Attribute { public DefaultExecutionOrderAttribute(int order) {} }
 public class RequireComponentAttribute : Attribute { public RequireComponentAttribute(params Type[] types) {} }
}
namespace TMPro { public class TMP_Text { public string text; public int MeshUpdates; public GameObject gameObject=new GameObject(); public void ForceMeshUpdate(bool ignoreActiveState) { MeshUpdates++; } } }
namespace UnityEngine.UI { public class Image { public Sprite sprite; } public class GraphicRaycaster : Object {} }
namespace Tetra.Data {
 public class FlexData {
  readonly Dictionary<string,FlexData> fields=new Dictionary<string,FlexData>();
  int? value;
  public FlexData this[string name] { get {
   if (!fields.TryGetValue(name,out var field)) fields[name]=field=new FlexData();
   return field;
  } }
  public int asInt { get=>value??0; set=>this.value=value; }
  public int asIntDef(int fallback) => value??fallback;
 }
}
namespace Tetra {
 public enum MemberType { Player, Bot, Viewer }
 public class SessionMember {
  public string AccountId, Nickname; public MemberType Type;
  public FlexData InputFlexData=new FlexData(), Avatar=new FlexData();
 }
 public static class TetraServer { public static FlexData ProfileFlexData=new FlexData(); public static bool IsConnected=true; }
}
public static class CardInteraction { public static bool CanAllCardsInteract; }
public class HokmAudioManager { public static HokmAudioManager Instance; public bool IsSFXMuted; }
public static class GameLog { public static void Log(string message) {} public static void LogWarning(string message) {} }
public partial class HokmGameSession {
 const int PLAYER_COUNT=4;
 public bool IsTutorial, IsLoading, IsCatchingUp, IsFriendlySession;
 public TestPlayer[] Players;
 public int MyPlayerIndex;
 public float Time;
 public int ReadyPacketsSent;
 public void NetCall(string method,params object[] args) { ReadyPacketsSent++; }
 public List<SessionMember> Members=new List<SessionMember>();
 public IEnumerator IEWait(float seconds) {
  while (seconds>0) { yield return true; seconds-=0.02f; }
 }
}
public class TestPlayer { public string DisplayName; }
public class HokmUIManager {
 public HokmGameSession session;
__NICKNAME_METHOD__
 public Sprite GetPlayerAvatarSprite(int playerIndex) => new Sprite { Id=playerIndex };
__SEAT_MAPPING__
}
public static class ProfileManager {
 public static Dictionary<string,Action<FlexData>> Pending=new Dictionary<string,Action<FlexData>>();
 public static int Requests;
 public static int? GetRemoteLevel(FlexData profile) {
  int value=profile?["Level"].asIntDef(-1)??-1;
  return value>=0 ? value : (int?)null;
 }
 public static void FetchUserProfileNetwork(string id,Action<FlexData> callback) { Requests++; Pending[id]=callback; }
 public static void Reset() { Pending.Clear(); Requests=0; TetraServer.ProfileFlexData=new FlexData(); }
}
public static class IntroTests {
 static int checks;
 static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool value,string label) { checks++; if (!value) throw new Exception(label); }
 static void Call(object target,string method) => target.GetType().GetMethod(method,Private).Invoke(target,null);
 static void Set(object target,string field,object value) => target.GetType().GetField(field,Private).SetValue(target,value);
 static T Get<T>(object target,string field) => (T)target.GetType().GetField(field,Private).GetValue(target);
 static HokmGameSession Session() {
  var s=new HokmGameSession();
  for(int i=0;i<4;i++) {
   var m=new SessionMember { AccountId="account"+i, Nickname="Player "+i, Type=MemberType.Player };
   m.InputFlexData[HokmGameSession.MatchIntroVersionInputKey].asInt=HokmGameSession.MatchIntroVersion;
   m.Avatar["Level"].asInt=i+10;
   s.Members.Add(m);
  }
  return s;
 }
 static void Prepare(HokmGameSession s,bool ready=true) {
  Call(s,"PrepareMatchIntro");
  if(ready) for(int i=0;i<s.Members.Count;i++) s.Net_MatchIntroReady(i);
 }
 static IEnumerator Opening(HokmGameSession s,float delay) =>
  (IEnumerator)s.GetType().GetMethod("IE_WaitForOpeningDeal",Private).Invoke(s,new object[]{delay});
 // Independent nested-coroutine runner: child completion resumes the parent in the same tick.
 static bool Step(Stack<IEnumerator> stack) {
  while(stack.Count>0) {
   var ie=stack.Peek();
   if(!ie.MoveNext()) { stack.Pop(); continue; }
   if(ie.Current is IEnumerator child) { stack.Push(child); continue; }
   return true;
  }
  return false;
 }
 static int Run(HokmGameSession s,IEnumerator ie) {
  var stack=new Stack<IEnumerator>(); stack.Push(ie);
  int ticks=0;
  while(Step(stack)) { s.Time+=0.02f; if(++ticks>1500) throw new Exception("Opening stalled"); }
  return ticks;
 }
 static MatchIntroUI.BadgeView Badge() => new MatchIntroUI.BadgeView {
  playerName=new TMP_Text(), goldName=new TMP_Text(), nameOutline=new TMP_Text(),
  avatar=new Image(), level=new TMP_Text(), goldLayer=new GameObject()
 };
 static MatchIntroUI View(HokmGameSession s) {
  var view=new MatchIntroUI(); var animator=new Animator(); var group=new CanvasGroup();
  view.Components[typeof(CanvasGroup)]=group; view.Components[typeof(Animator)]=animator;
  Set(view,"session",s); Set(view,"ui",new HokmUIManager {session=s}); Set(view,"introClip",new AnimationClip());
  Set(view,"introAudioSource",new AudioSource()); Set(view,"gameplayIntroSFX",new AudioClip());
  foreach(var name in new[]{"myBadge","teammateBadge","opponentFirstBadge","opponentSecondBadge"}) Set(view,name,Badge());
  Call(view,"Awake"); return view;
 }
 static void ProtocolAndClock() {
  foreach(float legacy in new[]{0.3f,0.6f}) {
   var s=Session(); Prepare(s);
   Check(s.HasMatchIntro&&s.IsMatchIntroPending,"All modern humans opt in");
   int ticks=Run(s,Opening(s,legacy));
   Check(ticks>=140&&ticks<=141&&!s.IsMatchIntroPending,"Shared 2.8 second opening for both paths");
   int later=Run(s,Opening(s,legacy));
   int baseline=Run(Session(),Session().IEWait(legacy));
   Check(later==baseline,"Later rounds keep legacy wait");
   var replay=Session(); replay.IsCatchingUp=true; replay.IsLoading=true; Prepare(replay);
   Check(Run(replay,Opening(replay,legacy))==ticks,"Replay preserves opening ticks");
   var delayed=Session(); Prepare(delayed); delayed.Time=1f;
   Run(delayed,Opening(delayed,legacy));
   Check(Math.Abs(delayed.Time-2.8f)<0.021f,"Deadline does not restart after a delayed entry");
   var old=Session(); old.Members[2].InputFlexData=new FlexData(); Prepare(old);
   Check(!old.HasMatchIntro&&Run(old,Opening(old,legacy))==baseline,"Mixed clients retain exact old timing");
  }
  var bot=Session(); bot.Members[1].Type=MemberType.Bot; bot.Members[1].InputFlexData=null; Prepare(bot);
  Check(bot.HasMatchIntro,"Bots need no capability flag");
  var future=Session(); future.Members[0].InputFlexData[HokmGameSession.MatchIntroVersionInputKey].asInt=HokmGameSession.MatchIntroVersion+1; Prepare(future);
  Check(!future.HasMatchIntro,"Different timing protocols do not mix");
  var tutorial=Session(); tutorial.IsTutorial=true; Prepare(tutorial);
  Check(!tutorial.HasMatchIntro,"Tutorial introduction remains unchanged");
  var incomplete=Session(); incomplete.Members.RemoveAt(3); Prepare(incomplete);
  Check(!incomplete.HasMatchIntro,"Incomplete roster cannot start intro");
 }
 static void NamesAndPremium() {
  var badge=Badge(); badge.SetName("Test name"); badge.SetPremium(true);
  Check(badge.goldName.text==badge.playerName.text&&badge.nameOutline.text==badge.playerName.text,"All name texts populated");
  Check(!badge.playerName.gameObject.activeSelf&&badge.goldName.gameObject.activeSelf&&badge.nameOutline.gameObject.activeSelf&&badge.goldLayer.activeSelf,"Premium names and ribbon");
  badge.SetPremium(false);
  Check(badge.playerName.gameObject.activeSelf&&!badge.goldName.gameObject.activeSelf&&!badge.nameOutline.gameObject.activeSelf&&badge.goldLayer.activeSelf,"Normal names keep the default ribbon overlay");
  badge.nameOutline=null; badge.SetPremium(true);
  Check(badge.playerName.gameObject.activeSelf&&!badge.goldName.gameObject.activeSelf,"Missing gold text keeps normal name");
  new MatchIntroUI.BadgeView().SetPremium(true);
 }
 static void FriendlyBotNames() {
  for(int local=0;local<4;local++) {
   ProfileManager.Reset(); var s=Session(); s.MyPlayerIndex=local; s.IsFriendlySession=true;
   s.Members[1].Type=MemberType.Bot; s.Members[1].Nickname="Borrowed real name";
   s.Members[3].Type=MemberType.Bot; s.Members[3].Nickname="Another borrowed name";
   Prepare(s); var ui=new HokmUIManager {session=s};
   Check(ui.GetPlayerNickname(1)=="ربات"&&ui.GetPlayerNickname(3)=="ربات","Friendly bots use a fixed display name regardless of sampled nickname");
   Check(ui.GetPlayerNickname(0)=="Player 0"&&ui.GetPlayerNickname(2)=="Player 2","Human names starting with Player are preserved");
   var view=View(s); Call(view,"LateUpdate");
   string[] names={"myBadge","teammateBadge","opponentFirstBadge","opponentSecondBadge"};
   int[] seats={0,2,1,3};
   for(int i=0;i<4;i++) {
    int player=(local+seats[i])%4;
    string expected=player%2==1 ? "ربات" : "Player "+player;
    var badge=Get<MatchIntroUI.BadgeView>(view,names[i]);
    Check(badge.playerName.text==expected&&badge.goldName.text==expected&&badge.nameOutline.text==expected,"All intro name layers match gameplay naming at every local seat");
   }
   Check(ProfileManager.Requests==2,"Friendly bots do not fetch borrowed user profiles for the intro");
   s.IsFriendlySession=false;
   Check(ui.GetPlayerNickname(1)=="Borrowed real name","Non-friendly bot naming is preserved");
   s.Members[1].Type=MemberType.Player; s.IsFriendlySession=true;
   Check(ui.GetPlayerNickname(1)=="Borrowed real name","A human seat retains its name when controlled by takeover logic");
  }
 }
 static void Presentation() {
  for(int local=0;local<4;local++) {
   ProfileManager.Reset(); var s=Session(); s.MyPlayerIndex=local; Prepare(s); s.Time=0.46f;
   var v=View(s); Call(v,"LateUpdate");
   var group=(CanvasGroup)v.Components[typeof(CanvasGroup)];
   var animator=(Animator)v.Components[typeof(Animator)];
   Check(group.alpha==1&&group.blocksRaycasts&&Math.Abs(animator.Normalized-0.2f)<0.0001f,"Presentation samples session clock");
   string[] names={"myBadge","teammateBadge","opponentFirstBadge","opponentSecondBadge"};
   int[] seats={0,2,1,3};
   for(int i=0;i<4;i++) {
    var b=Get<MatchIntroUI.BadgeView>(v,names[i]); int player=(local+seats[i])%4;
    Check(b.playerName.text=="Player "+player&&b.avatar.sprite.Id==player,"Correct badge seat for every local player");
   }
   Check(ProfileManager.Requests==4,"Profiles fetched once");
   int calls=0;
   v.FetchPlayerProfile("account0",_=>calls++);
   var response=new FlexData(); response["user"]["profile"]["GoldenPath"]["IsPremium"].asInt=1;
   response["user"]["profile"]["Level"].asInt=42;
   ProfileManager.Pending["account0"](response);
   v.FetchPlayerProfile("account0",_=>calls++);
   Check(calls==2&&ProfileManager.Requests==4,"Table UI joins pending requests and reuses cache");
   string badgeName=names[Array.IndexOf(seats,(4-local)%4)];
   var premium=Get<MatchIntroUI.BadgeView>(v,badgeName);
   Check(!premium.playerName.gameObject.activeSelf&&premium.level.text=="42","Async premium and level applied to correct player");
   s.IsCatchingUp=true; Call(v,"LateUpdate"); Check(group.alpha==0&&!group.blocksRaycasts,"Hide while catching up");
   s.IsCatchingUp=false; s.Time=1.5f; Call(v,"LateUpdate");
   Check(group.alpha==1&&Math.Abs(animator.Normalized-1.5f/2.3f)<0.0001f,"Resume at current frame, not frame zero");
   s.Time=2.3f; Call(v,"LateUpdate");
   Check(group.alpha==0&&!group.blocksRaycasts&&s.IsMatchIntroPending,"Post-intro pause is invisible and still gates dealing");
   var rejoin=View(s); Call(rejoin,"LateUpdate");
   Check(((CanvasGroup)rejoin.Components[typeof(CanvasGroup)]).alpha==0,"Rejoin never replays a completed intro");
  }
  ProfileManager.Reset(); var failedView=View(Session()); int failures=0;
  failedView.FetchPlayerProfile("failed",r=>{if(r==null) failures++;});
  ProfileManager.Pending["failed"](null);
  failedView.FetchPlayerProfile("failed",r=>{});
  Check(failures==1&&ProfileManager.Requests==2,"Failed profiles are retryable and do not block opening");
 }
 static void FreshSceneAndBots() {
  ProfileManager.Reset();
  var s=Session(); Prepare(s,false); s.IsLoading=true; s.IsCatchingUp=true;
  var stack=new Stack<IEnumerator>(); stack.Push(Opening(s,0.3f));
  for(int tick=0;tick<300;tick++) { Step(stack); s.Time+=0.02f; }
  Check(stack.Count>0&&s.IsMatchIntroPending&&!s.HasMatchIntroStarted,"Scene loading cannot consume intro and opening delay");
  UnityEngine.Time.unscaledTime=100f;
  Call(s,"TrySendMatchIntroReady");
  Check(s.ReadyPacketsSent==0,"Never send readiness while replaying initial packets");
  s.IsLoading=false; s.IsCatchingUp=false;
  Call(s,"TrySendMatchIntroReady");
  Check(s.ReadyPacketsSent==1&&!s.HasMatchIntroStarted,"Local readiness waits for echoed packets");
  s.Net_MatchIntroReady(-1); s.Net_MatchIntroReady(4);
  for(int i=0;i<3;i++) s.Net_MatchIntroReady(i);
  Check(!s.HasMatchIntroStarted,"Wait for last human scene");
  s.Net_MatchIntroReady(3);
  Check(s.HasMatchIntroStarted&&s.MatchIntroElapsed==0,"Shared intro starts after scene readiness, not OnSessionStart replay");
  var v=View(s); Call(v,"LateUpdate");
  Check(((CanvasGroup)v.Components[typeof(CanvasGroup)]).alpha==1,"Fresh scene displays intro after lengthy loading");
  float start=s.Time;
  int frames=0;
  while(Step(stack)) { s.Time+=0.02f; Check(++frames<150,"Opening completes after intro and half-second pause"); }
  Check(Math.Abs((s.Time-start)-2.8f)<0.021f,"Loaded opening has full 2.8 second budget");
  var clients=new[]{Session(),Session(),Session(),Session()};
  foreach(var client in clients) Prepare(client,false);
  for(int seat=0;seat<4;seat++) foreach(var client in clients) {
   client.Time=4f+seat; client.Net_MatchIntroReady(seat);
  }
  foreach(var client in clients) {
   client.Time=8f; client.Net_MatchIntroReady(3);
   Check(client.HasMatchIntroStarted&&Math.Abs(client.MatchIntroElapsed-1f)<0.0001f,"Every client uses the same last-ready timestamp; duplicate packets cannot restart intro");
  }
  var absent=Session(); Prepare(absent,false);
  Run(absent,Opening(absent,0.6f));
  Check(absent.Time>=22.8f&&absent.Time<22.85f&&!absent.IsMatchIntroPending,"Missing ready cannot stall game forever");
  var bots=Session();
  for(int i=1;i<4;i++) { bots.Members[i].Type=MemberType.Bot; bots.Members[i].InputFlexData=null; }
  Prepare(bots,false); bots.Time=6f;
  bots.Net_MatchIntroReady(0);
  Check(bots.HasMatchIntro&&bots.HasMatchIntroStarted,"One modern player with three bots starts without bot readiness or protocol fields");
  var botView=View(bots);
  foreach(var name in new[]{"myBadge","teammateBadge","opponentFirstBadge","opponentSecondBadge"}) {
   var badge=Get<MatchIntroUI.BadgeView>(botView,name); badge.goldName=null; badge.nameOutline=null;
  }
  Call(botView,"LateUpdate");
  Check(((CanvasGroup)botView.Components[typeof(CanvasGroup)]).alpha==1,"Bot match intro displays with all optional gold texts unattached");
  var mixed=Session(); mixed.Members[1].InputFlexData=new FlexData(); Prepare(mixed);
  var mixedView=View(mixed); Call(mixedView,"LateUpdate");
  Check(((CanvasGroup)mixedView.Components[typeof(CanvasGroup)]).alpha==0,"Old human clients keep the existing presentation and gameplay timing");
 }
 static void SmoothPresentation() {
  ProfileManager.Reset(); var s=Session(); Prepare(s,false);
  var v=View(s); var a=(Animator)v.Components[typeof(Animator)];
  Call(v,"LateUpdate");
  Check(ProfileManager.Requests==4&&!s.HasMatchIntroStarted,"Populate profiles before the shared intro starts");
  Check(Get<MatchIntroUI.BadgeView>(v,"myBadge").playerName.MeshUpdates==1,"Warm text meshes before visible movement");
  Check(((CanvasGroup)v.Components[typeof(CanvasGroup)]).alpha==0,"Warm-up stays invisible");
  for(int i=0;i<4;i++) s.Net_MatchIntroReady(i);
  Call(v,"LateUpdate"); int plays=a.PlayCalls, updates=a.UpdateCalls;
  Check(a.updateMode==AnimatorUpdateMode.UnscaledTime&&a.speed==1,"Animator advances using render time");
  float start=a.Normalized;
  for(int frame=0;frame<60;frame++) {
   // The session clock can repeat between fixed ticks while render frames keep advancing.
   a.RenderFrame(1f/60f); if(frame%6==0) s.Time+=0.1f;
   Call(v,"LateUpdate");
  }
  Check(a.PlayCalls==plays&&a.UpdateCalls==updates,"Steady playback never replays or manually samples the state each frame");
  Check(a.Normalized>start+0.4f,"Presentation continues smoothly between session ticks");
  s.IsCatchingUp=true; Call(v,"LateUpdate");
  Check(a.speed==0,"Hidden idle stops animation work");
  s.IsCatchingUp=false; s.Time=1.5f; Call(v,"LateUpdate");
  Check(a.PlayCalls==plays+2&&Math.Abs(a.Normalized-1.5f/2.3f)<0.0001f,"Catch-up seeks once, then resumes smooth playback");
 }
 static void IntroAudio() {
  ProfileManager.Reset(); var s=Session(); Prepare(s,false); var v=View(s);
  var source=Get<AudioSource>(v,"introAudioSource"); var clip=Get<AudioClip>(v,"gameplayIntroSFX");
  Check(!source.playOnAwake&&!source.loop&&source.Plays==0,"Audio never starts when the scene opens");
  Check(source.clip==clip&&clip.Loads==1,"Correct clip is decoded before visible playback");
  Call(v,"LateUpdate"); Check(source.Plays==0,"Scene readiness wait remains silent");
  for(int i=0;i<4;i++) s.Net_MatchIntroReady(i);
  s.Time=0.46f; Call(v,"LateUpdate");
  Check(source.Plays==1&&Math.Abs(source.time-0.46f)<0.0001f,"Intro audio starts in the same frame and at the same offset as the animation");
  for(int i=0;i<60;i++) Call(v,"LateUpdate");
  s.IsCatchingUp=true; Call(v,"LateUpdate"); s.IsCatchingUp=false; s.Time=1f; Call(v,"LateUpdate");
  Check(source.Plays==1,"Rendering and reconnect catch-up cannot replay intro audio");
  s.Time=2.3f; Call(v,"LateUpdate");
  Check(source.isPlaying,"An audio tail can finish after the visual intro");
  Call(v,"OnDisable"); Check(!source.isPlaying,"Disabling the intro stops its dedicated source");
  var completed=View(s); Call(completed,"LateUpdate");
  Check(Get<AudioSource>(completed,"introAudioSource").Plays==0,"Rejoining after intro stays silent");
  HokmAudioManager.Instance=new HokmAudioManager { IsSFXMuted=true };
  var muted=Session(); Prepare(muted); var mutedView=View(muted); Call(mutedView,"LateUpdate");
  Check(Get<AudioSource>(mutedView,"introAudioSource").Plays==0,"Game SFX mute is respected");
  HokmAudioManager.Instance=null;
  var shortSession=Session(); Prepare(shortSession); shortSession.Time=2f;
  var shortView=View(shortSession); Get<AudioClip>(shortView,"gameplayIntroSFX").length=1f; Call(shortView,"LateUpdate");
  Check(Get<AudioSource>(shortView,"introAudioSource").Plays==0,"A late entry cannot restart an already-finished sound");
 }
 static HokmGameSession PalaceSession(int host=1) {
  var s=Session();
  foreach(var m in s.Members) m.InputFlexData[HokmGameSession.PalaceIntroVersionInputKey].asInt=HokmGameSession.PalaceIntroVersion;
  s.Members[host].InputFlexData[HokmGameSession.FriendlyHostInputKey].asInt=1;
  return s;
 }
 static void PalaceIntro() {
  ProfileManager.Reset();
  float zoom=HokmGameSession.PalaceIntroSeconds;
  var s=PalaceSession(); Prepare(s);
  Check(s.HasPalaceIntro&&s.PalaceHostAccountId=="account1","All updated humans get the host palace zoom");
  Check(s.HasMatchIntroStarted&&s.MatchIntroElapsed==0f,"Badges open the match");
  var v=View(s); var group=(CanvasGroup)v.Components[typeof(CanvasGroup)];
  s.Time=0.46f; Call(v,"LateUpdate");
  Check(group.alpha==1&&Math.Abs(s.MatchIntroElapsed-0.46f)<0.001f,"Badges play over the palace");
  s.Time=2.31f; Call(v,"LateUpdate"); Check(group.alpha==0&&s.IsMatchIntroPending,"Badges leave while the zoom continues");
  var timed=PalaceSession(); Prepare(timed); Run(timed,Opening(timed,0.3f));
  Check(Math.Abs(timed.Time-zoom-2.8f)<0.021f,"Deal follows the badges and the zoom");
  var old=PalaceSession(); old.Members[2].InputFlexData=new FlexData();
  old.Members[2].InputFlexData[HokmGameSession.MatchIntroVersionInputKey].asInt=HokmGameSession.MatchIntroVersion;
  Prepare(old); Run(old,Opening(old,0.3f));
  Check(!old.HasPalaceIntro&&old.PalaceHostAccountId=="account1"&&Math.Abs(old.Time-2.8f)<0.021f,"One older human keeps the timing every client expects, and only updated clients show the palace");
  var oldHost=PalaceSession(); oldHost.Members[1].InputFlexData[HokmGameSession.PalaceIntroVersionInputKey].asInt=0; Prepare(oldHost);
  Check(!oldHost.HasPalaceIntro&&oldHost.PalaceHostAccountId=="account1","An older host still has a palace");
  var bots=PalaceSession(0);
  for(int i=1;i<4;i++) { bots.Members[i].Type=MemberType.Bot; bots.Members[i].InputFlexData=null; }
  Prepare(bots); Check(bots.HasPalaceIntro,"Bots do not block the zoom");
  bots.Members[0].Type=MemberType.Bot; Prepare(bots); Check(bots.PalaceHostAccountId==null,"A bot is never the host");
  var none=Session(); Prepare(none);
  Check(none.IsPalaceTableResolved&&!none.HasPalaceIntro&&none.PalaceHostAccountId==null,"Normal tables have no palace");
  var wait=PalaceSession(); UnityEngine.Time.unscaledTime=200f; Prepare(wait,false);
  Call(wait,"TrySendMatchIntroReady"); Check(wait.ReadyPacketsSent==0,"Ready waits for the palace");
  wait.MarkPalaceViewReady(); Call(wait,"TrySendMatchIntroReady"); Check(wait.ReadyPacketsSent==1,"Loaded palace releases ready");
  var slow=PalaceSession(); Prepare(slow,false); UnityEngine.Time.unscaledTime=204.1f;
  Call(slow,"TrySendMatchIntroReady"); Check(slow.ReadyPacketsSent==1,"A palace that never loads delays ready by four seconds at most");
 }
 public static void RunAll() {
  ProtocolAndClock(); NamesAndPremium(); FriendlyBotNames(); Presentation(); FreshSceneAndBots(); SmoothPresentation(); IntroAudio(); PalaceIntro();
  Console.WriteLine(checks+" match intro checks passed.");
 }
}
'@
$code = $code.Replace('__SEAT_MAPPING__', $seatMapping)
$code = $code.Replace('__NICKNAME_METHOD__', $nicknameMethod)
foreach ($source in @($sessionSource, $uiSource)) {
    $code += "`n" + [regex]::Replace($source, '(?m)^using [^\r\n]+;\r?\n', '')
}
$references = (Get-ChildItem (Join-Path $PSHOME 'ref/*.dll')).FullName
Add-Type -TypeDefinition $code -ReferencedAssemblies $references -CompilerOptions '/nowarn:0649'
[IntroTests]::RunAll()

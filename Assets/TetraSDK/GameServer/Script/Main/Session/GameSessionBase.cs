
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Tetra.Connection;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;

namespace Tetra
{
    public partial class GameSessionBase : NetworkGameSessionObject
    {
        public bool Auto2DPhysicsSimulations = true;
        public string Id;
        public int IdHash;
        public TetraServer.MatchConfig MatchConfig = new TetraServer.MatchConfig();
        public bool VideoMode { get; private set; }

        public static GameSessionBase Instance
        {
            get
            {
                if (_instnace)
                    return _instnace;
                else
                {
                    _instnace = FindObjectOfType<GameSessionBase>();
                }

                return _instnace;
            }
        }

        private static GameSessionBase _instnace;

        public float ServerTimeInterval { get; set; }

        public float NetworkLatency { get; private set; }


        private float IntepolateGameTime { get; set; }

        private float simulateTime;
        private float offsetTime = 0;
        public List<SessionMember> Members = new List<SessionMember>();
        public List<SessionTeam> Teams = new List<SessionTeam>();
        public SessionMember OwnerPlayer { get; private set; }

        // private readonly List<Packet_BufferBytes> payload_determinestic = new List<Packet_BufferBytes>();
        private readonly List<Packet_BufferBase> packetBuffer_base = new List<Packet_BufferBase>();

        private readonly List<GS_OBJECT_INFO> sessionObjects = new List<GS_OBJECT_INFO>();
        private readonly List<GS_OBJECT_INFO> newRegisterObjects = new List<GS_OBJECT_INFO>();
        private readonly List<GS_OBJECT_INFO> newDestroyObjects = new List<GS_OBJECT_INFO>();

        private List<KeyEntityData> keyEntityDatas = new List<Tetra.KeyEntityData>();
        private List<Entity> valueEntity = new List<Entity>();

        public FlexData ClientFlexData = new FlexData();
        private readonly Dictionary<int, FlexData> _temp_member_clientFlexData = new Dictionary<int, FlexData>();
        private readonly Dictionary<int, FlexData> _temp_team_ClientFlexData = new Dictionary<int, FlexData>();

        public float Time { get; private set; }
        public float UnScaledTime { get; private set; }
        public float TimeScale { get; set; }

        public float DeltaTime { get; private set; }
        public float UnScaledDeltaTime { get; private set; }
        public bool IsFinishedGame { get; private set; }

        public bool IsLoading
        {
            get { return simulateTime <= LoadingTime; }
        }
        private float LoadingTime { get; set; }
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
        public void SetResponseLatency(float latency)
        {
            ResponseLatency = latency;
        }
        public override void Awake()
        {
            TimeScale = 1;
            Time = 0;
            UnScaledDeltaTime = updateInterval;
            DeltaTime = UnScaledDeltaTime;
            base.Awake();
        }

        public virtual void Start()
        {
            lastUpdated = UnityEngine.Time.time;

            if (TetraServer.BindSession(this))
                isInit = true;

            isOnline = TetraServer.IsOnline;
        }
        private void OnDestroy()
        {
            TetraServer.UnBuindSession(this);
        }
        private bool isInit;
        public bool IsSandboxMode { get; private set; }

        private bool isOnline;


        private float updateInterval = 0.02f;
        private float lastUpdated = 0f;

        // private float _networkLatency
        private float ResponseLatency { get; set; }
        public virtual void Update()
        {
            if (isOnline)
            {
                latency_s2 =
                    Mathf.Lerp(latency_s2, latency_s1, UnityEngine.Time.deltaTime * 12f);

                NetworkLatency = Mathf.Lerp(NetworkLatency, latency_s2, UnityEngine.Time.deltaTime * 12f);

            }


            while (lastUpdated < UnityEngine.Time.time)
            {
                lastUpdated += updateInterval;
                CustomFixedUpdate();
            }
        }
        float speedMul = 1;
        private void CustomFixedUpdate()
        {
            // float dt = 1f / 30f;
            if (isInit)
            {
                if (IsSandboxMode)
                {
                    RowServerTime += updateInterval;
                    IntepolateGameTime = RowServerTime;
                }
                else
                {
                    if (!Close)
                        offsetTime = Mathf.Max(ResponseLatency, NetworkLatency);
                    else
                        offsetTime = 0;


                    if (isOnline)
                    {
                        float m = Mathf.Clamp(1f + ((RowServerTime - IntepolateGameTime - offsetTime) * 3), 0.7f, 1.2f);
                        speedMul = Mathf.Lerp(speedMul, m, updateInterval * 4f);
                        // speedMul = 1;
                        IntepolateGameTime = Mathf.Min(IntepolateGameTime + updateInterval * speedMul, RowServerTime);

                        if (RowServerTime - 2f > IntepolateGameTime)
                        {
                            // Debug.Log("Move to");
                            IntepolateGameTime = Mathf.Max(IntepolateGameTime, RowServerTime - offsetTime);
                        }

                    }
                }

                #region Simulate physics and packets
                while (simulateTime < IntepolateGameTime - (Close ? 0 : updateInterval))
                {
                    simulateTime += updateInterval;
                    UnScaledDeltaTime = updateInterval;
                    DeltaTime = UnScaledDeltaTime * TimeScale;

                    Time += DeltaTime;
                    UnScaledTime += UnScaledDeltaTime;

                    #region Register new objects
                    if (newRegisterSessionObjectFalg)
                    {
                        foreach (GS_OBJECT_INFO sO in newRegisterObjects)
                            sessionObjects.Add(sO);

                        List<GS_OBJECT_INFO> clone = newRegisterObjects.ToList();
                        newRegisterObjects.Clear();
                        newRegisterSessionObjectFalg = false;

                        foreach (GS_OBJECT_INFO sO in clone)
                        {
                            try
                            {
                                if (!sO.IsDestroy)
                                    sO.TargetObject.NetStart();
                            }
                            catch (Exception e)
                            {
                                Debug.LogError(e.StackTrace);
                            }
                        }
                    }
                    #endregion

                    #region Destroy
                    if (newDestroySessionObjectFalg)
                    {
                        foreach (GS_OBJECT_INFO gS_OBJECT_INFO in newDestroyObjects)
                            sessionObjects.Remove(gS_OBJECT_INFO);

                        List<GS_OBJECT_INFO> clone = newDestroyObjects.ToList();
                        newDestroyObjects.Clear();
                        newDestroySessionObjectFalg = false;

                        foreach (GS_OBJECT_INFO sO in clone)
                        {
                            if (!sO.IsDestroy)
                            {
                                sO.IsDestroy = true;
                                try
                                {
                                    sO.TargetObject.OnNetDestroy();
                                }
                                catch (Exception e)
                                {
                                    Debug.LogError(e.StackTrace);
                                }

                                DestroyImmediate(sO.TargetObject.gameObject);

                            }
                        }

                    }
                    #endregion

                    #region Payload bytes
                    if (packetBuffer_base_flag)
                    {
                        bool f = false;
                        foreach (Packet_BufferBase pB in packetBuffer_base)
                        {
                            if (pB.serverTime <= simulateTime)
                            {
                                if (pB is Packet_BufferBytes)
                                {
                                    Packet_BufferBytes p = (Packet_BufferBytes)pB;

                                    SessionMember player = Members.Find(i => i.PlayerId == p.playerId);
                                    if (player != null)
                                    {
                                        GS_OBJECT_INFO so = sessionObjects.Find(i => i.ObjectId == p.objectId);

                                        if (so != null)
                                        {
                                            try
                                            {
                                                if (!so.IsDestroy)
                                                    so.TargetObject.OnRecievedPacket(player, p.bytes, true);
                                            }
                                            catch (Exception e)
                                            {
                                                Debug.LogError(e.StackTrace);
                                            }
                                        }
                                    }

                                }
                                else
                                if (pB is _Packet_Buffer_BB)
                                {
                                    _Packet_Buffer_BB p = (_Packet_Buffer_BB)pB;

                                    OnRecievedDeteminesticMessage(JObject.Parse(Encoding.UTF8.GetString(p.bytes)));
                                }
                                f = true;
                            }
                            else
                            {
                                break;
                            }
                        }

                        if (f)
                            packetBuffer_base.RemoveAll(i => i.serverTime <= simulateTime);

                        if (packetBuffer_base.Count == 0)
                            packetBuffer_base_flag = false;
                    }
                    #endregion

                    #region Update session objects
                    foreach (GS_OBJECT_INFO sO in sessionObjects)
                    {
                        try
                        {
                            if (!sO.IsDestroy)
                                sO.TargetObject.NetUpdate();
                        }
                        catch (Exception e)
                        {
                            Debug.LogError(e.StackTrace);
                        }
                    }
                    #endregion

                    #region Simulate physics
                    if (Auto2DPhysicsSimulations)
                    {
                        if (TimeScale != 0)
                            Physics2D.Simulate(DeltaTime);
                    }
                    #endregion



                }
                #endregion
            }

            if (initSandBoxFlag)
                _InitSandBox(_initSetup);
        }
        protected List<float> sampleLatency = new List<float>();
        protected float prevTime_ServerTimeInterval;
        protected float prevTime_ServerTimeInterval2;

        public void OnRecievedRowPacket(byte[] bytes)
        {

            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    switch (br.ReadByte())//Get packet type
                    {
                        case 0://0 is Time
                            {
                                byte mode = br.ReadByte();
                                float t = br.ReadSingle();
                                if (mode == 1)
                                {

                                    if (RowServerTime != 0)
                                        ServerTimeInterval = t - prevTime_ServerTimeInterval;

                                    prevTime_ServerTimeInterval = t;

                                    float dt = Mathf.Abs(UnityEngine.Time.unscaledTime - recieved_timePakcet_time);

                                    float latency =
                                        Mathf.Abs(prevTime_ServerTimeInterval2 - dt) * 2f;

                                    if (latency > 1)
                                        latency = 1;

                                    prevTime_ServerTimeInterval2 = dt;

                                    sampleLatency.Add(latency);
                                    if (sampleLatency.Count > 20)
                                        sampleLatency.RemoveAt(0);

                                    latency = Mathf.Lerp(sampleLatency.Max(), sampleLatency.Average(), 0.3f);

                                    latency_s1 = latency;
                                    recieved_timePakcet_time = UnityEngine.Time.unscaledTime;

                                }

                                RowServerTime = t;

                            }
                            break;
                        case 1://1 is Action
                            {
                                float serverTime = br.ReadSingle();

                                int playerId = br.ReadInt32();
                                int objectId = br.ReadInt32();

                                float simulateTime = br.ReadSingle();



                                byte[] payload = br.ReadBytes(br.ReadInt32());

                                Packet_BufferBytes packet = new Packet_BufferBytes
                                {
                                    bytes = payload,
                                    objectId = objectId,
                                    serverTime = serverTime,
                                    senderSimulateTime = simulateTime,
                                    playerId = playerId
                                };
                                //Util.Log("Deterministic " + time);
                                packetBuffer_base_flag = true;
                                packetBuffer_base.Add(packet);

                                RowServerTime = serverTime;
                            }
                            break;
                        case 2://Message
                            {
                                float time = br.ReadSingle();
                                byte[] payload = br.ReadBytes(br.ReadInt32());
                                _Packet_Buffer_BB packet = new _Packet_Buffer_BB
                                {
                                    serverTime = time,
                                    bytes = payload
                                };

                                // Debug.Log("Deterministic " + time);
                                packetBuffer_base_flag = true;
                                packetBuffer_base.Add(packet);

                                RowServerTime = time;

                            }
                            break;
                        case 5://EndLoading
                            {
                                LoadingTime = br.ReadSingle();
                            }
                            break;
                        case 6://Closing
                            {
                                Close = true;
                                float time = br.ReadSingle();
                                RowServerTime = time;
                                Debug.Log("Closing..........................");
                            }
                            break;
                    }
                }
            }
        }
        private bool Close;
        private float recieved_timePakcet_time;
        private float latency_s1, latency_s2;

        public float RowServerTime { get; private set; }


        public override void NetStart()
        {
            base.NetStart();

        }

        public override void NetUpdate()
        {
            base.NetUpdate();

        }

        public virtual void OnEnterMember(SessionMember sp)
        {

        }

        public virtual void OnExitMember(SessionMember sp)
        {

        }

        public virtual void OnGiveUpMember(SessionMember sp)
        {

        }

        public virtual void OnFinishedGame(FinishResult result)
        {

        }
        public virtual void OnSessionStart()
        {

        }
        public virtual void OnSessionEnd()
        {

        }

        private void _EnterMember(SessionMember sM, bool forceOwner = false)
        {

            SessionMember sessionMember = Members.Find(i => i.PlayerId == sM.PlayerId);

            if (sessionMember == null)
            {
                sM.ClientFlexData = new FlexData();
                Members.Add(sM);

                sessionMember = sM;
            }
            else
            {
                sessionMember.Left = false;
            }

            if (_temp_member_clientFlexData.ContainsKey(sM.PlayerId))
            {
                sessionMember.ClientFlexData = _temp_member_clientFlexData[sM.PlayerId];
            }


            SessionTeam team = Teams.Find(i => i.TeamId == sM.TeamId);

            if (team == null)
            {
                team = new SessionTeam()
                {
                    GameSessionBase = this,
                    TeamId = sM.TeamId,
                    ClientFlexData = new FlexData()
                };
                Teams.Add(team);
            }

            if (_temp_team_ClientFlexData.ContainsKey(team.TeamId))
            {
                team.ClientFlexData = _temp_team_ClientFlexData[sM.TeamId];
            }

            try
            {
                if (forceOwner || (TetraServer.AccountId != null && sM.AccountId.Equals(TetraServer.AccountId)))
                {
                    OwnerPlayer = sessionMember;

                    sessionMember.Owner = true;
                }

                OnEnterMember(sessionMember);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }

        }
        private void OnRecievedDeteminesticMessage(JObject message)
        {

            string type = (string)message["Type"];


            switch (type)
            {
                case "SessionData":
                    {
                        SetRandomState((int)message["Seed"]);
                        MatchConfig = TetraServer.MatchConfig.Parse((JObject)message["GameSession"]["Config"]);
                        keyEntityDatas = Util.JsonToListOfOvjects<KeyEntityData>((string)message["GameSession"]["KeyEntities"]);
                        valueEntity = Util.JsonToListOfOvjects<Entity>((string)message["GameSession"]["DataEntities"]);
                        ClientFlexData = FlexData.Parse((JObject)message["ClientFlexData"]);
                    }
                    break;
                case "EnterMember":
                    {
                        SessionMember sM = new SessionMember((JObject)message["Member"]);
                        _EnterMember(sM);
                    }
                    break;
                case "ExitMember":
                    {
                        int playerId = (int)message["PlayerId"];
                        SessionMember sp = Members.Find(i => i.PlayerId == playerId);
                        if (sp != null)
                        {
                            sp.Left = true;
                            try
                            {
                                OnExitMember(sp);
                            }
                            catch (Exception e)
                            {
                                Debug.LogError(e);
                            }
                        }
                    }
                    break;
                case "GiveupMember":
                    {
                        int playerId = (int)message["PlayerId"];
                        SessionMember sp = Members.Find(i => i.PlayerId == playerId);

                        if (sp != null)
                        {
                            try
                            {
                                sp.Giveup = true;
                                OnGiveUpMember(sp);
                            }
                            catch (Exception e)
                            {
                                Debug.LogError(e);
                            }
                        }
                    }
                    break;
                case "FinishedGame":
                    {
                        IsFinishedGame = true;

                        FinishResult result = FinishResult.Parse((JObject)message["FinishResult"]);

                        try
                        {
                            TetraServer.HasGameSession = false;
                            OnFinishedGame(result);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError(e);
                        }

                    }
                    break;
                case "OnSessionStart":
                    {
                        try
                        {
                            OnSessionStart();
                        }
                        catch (Exception e)
                        {
                            Debug.LogError(e);
                        }

                    }
                    break;
                case "SyncClientFlexData":
                    {
                        JObject changes = (JObject)message["Changes"];

                        if (changes["GameSession"] != null)
                            ClientFlexData = FlexData.Parse((JObject)changes["GameSession"]);

                        foreach (JObject memObject in (JArray)changes["Memebers"])
                        {
                            int playerId = (int)memObject["PlayerId"];

                            FlexData fd = FlexData.Parse((JObject)memObject["ClientFlexData"]);

                            if (_temp_member_clientFlexData.ContainsKey(playerId))
                                _temp_member_clientFlexData[playerId] = fd;
                            else
                                _temp_member_clientFlexData.Add(playerId, fd);

                            SessionMember sessionMember = Members.Find(i => i.PlayerId == playerId);
                            if (sessionMember != null)
                                sessionMember.ClientFlexData = fd;
                        }

                        foreach (JObject teamObject in (JArray)changes["Teams"])
                        {
                            int teamId = (int)teamObject["TeamId"];


                            FlexData fd = FlexData.Parse((JObject)teamObject["ClientFlexData"]);

                            if (_temp_team_ClientFlexData.ContainsKey(teamId))
                                _temp_team_ClientFlexData[teamId] = fd;
                            else
                                _temp_team_ClientFlexData.Add(teamId, fd);

                            SessionTeam sessionTeam = Teams.Find(i => i.TeamId == teamId);
                            if (sessionTeam != null)
                            {
                                sessionTeam.ClientFlexData = fd;
                            }
                        }


                        //Debug.Log("Global" + " : " + ClientFlexData.ToString());
                        foreach (SessionTeam team in Teams)
                        {
                            //Debug.Log(team.TeamId + " : " + team.ClientFlexData.ToString());
                            foreach (SessionMember memeber in team.Members)
                            {

                                //Debug.Log(memeber.Nickname + " : " + memeber.ClientFlexData.ToString());
                            }
                        }

                    }
                    break;

            }
        }

        public void SendSessionObjectPayload(int objectId, byte[] payload)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter br = new BinaryWriter(ms))
                {
                    br.Write((byte)1);//SessiobObject
                    br.Write(objectId);

                    br.Write(simulateTime);//simulate time

                    br.Write(payload.Length);
                    br.Write(payload);
                }
                SendPacket(ms.ToArray(), false);
            }
        }

        private void SendDeteminesticMessage(JObject message)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter br = new BinaryWriter(ms))
                {
                    br.Write((byte)2);//DeteminesticMessage
                    byte[] bytes = Encoding.UTF8.GetBytes(message.ToString());

                    br.Write(bytes.Length);
                    br.Write(bytes);
                }
                SendPacket(ms.ToArray(), false);
            }
        }

        private void SendPacket(byte[] bytes, bool compress)
        {

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write((byte)10); //type 10 = Game session row packet
                    bw.Write(IdHash);
                    bw.Write(bytes.Length);
                    bw.Write(bytes);
                    TetraServer.Send(ms.ToArray(), compress, true);
                }

            }

        }

        private int IdGenerator { get; set; }
        private bool newRegisterSessionObjectFalg;
        public static void RegisterSessionObject(GS_OBJECT_INFO info)
        {


            info.TargetObject.SetRandomState(Instance.RandomRange(0, 1000));

            Instance.IdGenerator++;
            info.ObjectId = Instance.IdGenerator;

            Instance.newRegisterObjects.Add(info);
            Instance.newRegisterSessionObjectFalg = true;
        }

        private bool newDestroySessionObjectFalg;
        public static void DestroySessionObject(GS_OBJECT_INFO info)
        {
            Instance.newDestroyObjects.Add(info);
            Instance.newDestroySessionObjectFalg = true;
        }

        public void Giveup()
        {
            JObject packet = new JObject();
            packet["Type"] = "Giveup";
            SendDeteminesticMessage(packet);
        }

        public void FinishGame(FinishInfo data = null)
        {
            JObject packet = new JObject();
            packet["Type"] = "Finish";
            if (data != null)
                packet["Info"] = data.ToJObject();
            else
                packet["Info"] = null;

            SendDeteminesticMessage(packet);
        }

        #region SandBox
        [System.Serializable()]
        public class CustomInitSetup
        {
            public int seed = 0;
            public float Speed = 1;

            public string FlexDataTemplate;

            public TetraServer.NetworkMode Mode;
            public List<Team> Teams = new List<Team>();

            [System.Serializable()]
            public class Team
            {
                public List<Member> Members;
            }
            [System.Serializable()]
            public class Member
            {
                public string Nickname;
                public bool isOwner;
                public string InputFlexData = "";
                public MemberType Type;
            }
        }

        private CustomInitSetup _initSetup;
        private bool initSandBoxFlag;
        private bool packetBuffer_base_flag;

        public void InitSandBox(CustomInitSetup initSetup)
        {
            _initSetup = initSetup;
            initSandBoxFlag = true;
        }
        private void _InitSandBox(CustomInitSetup initSetup)
        {
            initSandBoxFlag = false;
            int teamId = 0;
            int PlayerId = 0;

            IdGenerator = 0;
            if (initSetup.seed == -1)
            {
                int s = DateTime.Now.Millisecond;
                SetRandomState(s);
                UnityEngine.Random.InitState(s);
            }
            else
            {
                SetRandomState(initSetup.seed);
                UnityEngine.Random.InitState(initSetup.seed);
            }

            simulateTime = 0;
            IntepolateGameTime = 0;
            Time = 0;
            Teams.Clear();
            Teams.TrimExcess();
            Members.Clear();
            Members.TrimExcess();
            foreach (GS_OBJECT_INFO so in sessionObjects)
            {
                if (so != null && so.TargetObject != this)
                    so.TargetObject.NetDestroy();
            }
            sessionObjects.Clear();
            sessionObjects.TrimExcess();
            newRegisterObjects.Clear();
            newRegisterObjects.TrimExcess();

            RegisterSessionObject(ObjectInfo);


            UnityEngine.Time.timeScale = initSetup.Speed;


            MatchConfig = new TetraServer.MatchConfig();


            MatchConfig.Name = "Custom init";
            MatchConfig.NetworkMode = initSetup.Mode;

            if (initSetup.Teams.Count > 0)
            {
                MatchConfig.Teams = initSetup.Teams.Count;
                if (initSetup.Teams[0].Members.Count > 0)
                    MatchConfig.TeamMembers = initSetup.Teams[0].Members.Count;
            }

            foreach (CustomInitSetup.Team team in initSetup.Teams)
            {
                teamId++;
                foreach (CustomInitSetup.Member member in team.Members)
                {
                    PlayerId++;

                    SessionMember sm = new SessionMember();

                    sm.Nickname = member.Nickname;
                    sm.Owner = member.isOwner;
                    sm.TeamId = teamId;
                    sm.PlayerId = PlayerId;
                    sm.Type = member.Type;
                    sm.AccountId = Guid.NewGuid().ToString().Substring(0, 5);
                    if (member.InputFlexData != "")
                        sm.InputFlexData = FlexData.Parse(JObject.Parse(member.InputFlexData));
                    else
                        sm.InputFlexData = new FlexData();

                    _EnterMember(sm, sm.Owner);
                }
            }

            isInit = true;
            IsSandboxMode = true;

            OnSessionStart();
        }
        #endregion



        public class GS_OBJECT_INFO
        {
            public int ObjectId { get; set; }
            public bool IsDestroy { get; set; }
            public NetworkGameSessionObject TargetObject { get; set; }
        }
    }

}

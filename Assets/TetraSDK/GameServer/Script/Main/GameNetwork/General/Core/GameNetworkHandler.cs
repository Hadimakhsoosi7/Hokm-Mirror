using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Tetra.Core;
using UnityEngine;

namespace Tetra.GameNetwork.General.Core
{
    public class GameNetworkHandler : MonoBehaviour
    {
        #region Auto Startup
        //[RuntimeInitializeOnLoadMethod()]
        private static void AutoStartup()
        {
            Debug.Log("Tetra Network is ready!");
            instance = Instance;
            VirtualGameServerHandler.Instance.Wakeup();
        }
        #endregion
        #region Instance
        private static GameNetworkHandler instance;
        private static bool instanceFlag;
        public static GameNetworkHandler Instance
        {
            get
            {
                if (instanceFlag)
                    return instance;
                else
                {
                    GameObject gameObject = new GameObject("__TETRA_GAME_NETWORK__", typeof(GameNetworkHandler));
                    gameObject.hideFlags = HideFlags.DontSave;
                    instance = gameObject.GetComponent<GameNetworkHandler>();
                    instanceFlag = true;
                    return instance;
                }
            }
        }
        #endregion
        #region Network Metrics
        public static long OutputBytes { get; private set; }
        public static long InputBytes { get; private set; }
        #endregion
        #region Time
        public static int SendRateMs = 50;

        public static float Ping { get; private set; }
        public static float PingSec { get { return Ping / 1000f; } }
        public static double Time { get; private set; }
        public static double ServerTime { get { return Time + PingSec / 2f; } }
        public static double TimeView { get; private set; }
        public static float LocalTime { get { return (float)(Time - MyEnterTime); } }
        public static float LocalTimeView { get { return (float)(TimeView - MyEnterTime); } }
        public static float WallOffset { get { return Math.Max(SendRateMs / 1000f, PingSec); } }
        public static float DeltaTime { get; private set; }
        public static double MyEnterTime { get; private set; }

        private double LastTime { get; set; }
        public static int LagPing { get; set; }

        private float timer_ParamSyncFPS;
        private float timer_PingSyncFPS;

        #endregion
        private Dictionary<string, NetworkObject> resourceAddressToSourceObject = new Dictionary<string, NetworkObject>();
        public readonly Dictionary<string, Player> players_accId = new Dictionary<string, Player>();
        public readonly Dictionary<uint, Player> players_playerId = new Dictionary<uint, Player>();
        private readonly List<NetworkObject> netObjects = new List<NetworkObject>();
        private readonly List<NetworkObject> myNetObjects = new List<NetworkObject>();

        public readonly Dictionary<uint, NetworkObject> idToNetObjects = new Dictionary<uint, NetworkObject>();

        private List<NetObject_MethodClass> netFixedUpdateMethods = new List<NetObject_MethodClass>();
        private List<NetObject_MethodClass> netUpdateMethods = new List<NetObject_MethodClass>();

        private readonly List<byte[]> outputBuffer = new List<byte[]>();
        public Player OwnerPlayer { get; set; }
        public static bool IsSandBox = true;
        public static bool IsMirrorMode = true;
        #region Rewind
        private List<SnapshotClass> rewind_snapshots = new List<SnapshotClass>();
        private List<RewindIncomeBytes> rewind_incomeBytes = new List<RewindIncomeBytes>();
        public List<NetworkObject> changedNetworksParam = new List<NetworkObject>();
        static byte[] rewind_data;
        #endregion
        float autoSnapshot;

        private Dictionary<int, string> hashToResourceAddress = new Dictionary<int, string>();
        public uint MyPlayerId { get; set; }
        private void Start()
        {

            StartCoroutine(LagSimulation());
            DeltaTime = 1f / 60f;

            //foreach (var i in Resources.FindObjectsOfTypeAll<NetworkObject>())
            //{
            //    string address = EditorUtil.FindResourceAddress(i);
            //    if (address != null)
            //    {
            //        int hashAddress = Util.CalculateHash(address);
            //        hashToResourceAddress.Add(hashAddress, address);
            //        // Debug.Log(hashAddress + " " + address);
            //    }
            //}
        }
        IEnumerator LagSimulation()
        {
            while (true)
            {
                float t = UnityEngine.Random.Range(0, 0);
                float t2 = UnityEngine.Random.Range(100, 400);
                LagPing = (int)t;
                yield return new WaitForSeconds(t2 / 1000f);
            }
        }
        public void Update()
        {
            #region PING
            rawPing2 = Mathf.Lerp(rawPing2, rawPing, UnityEngine.Time.deltaTime * 6);
            rawPing3 = Mathf.Lerp(rawPing3, rawPing2, UnityEngine.Time.deltaTime * 6);
            Ping = Mathf.Lerp(Ping, rawPing3, UnityEngine.Time.deltaTime * 6);
            #endregion

            TimeView += UnityEngine.Time.deltaTime;
            var wall = 0;
            if (TimeView > LastTime - wall)
                TimeView = LastTime - wall;

            #region Net Update enterpolate logic
            while (Time < TimeView)
            {
                Time += DeltaTime;
                #region Income Packets
                foreach (var i in incomeBytesBuffer_inQuery)
                {
                    if (i.Time <= Time)
                        IncomeActionBytes(i.Type, i.Data, i.Time);
                }
                incomeBytesBuffer_inQuery.RemoveAll(i => i.Time <= Time);
                #endregion
                //foreach (var i in netFixedUpdateMethods)
                //{
                //    try { i.fieldInfo.Invoke(i.monoBehaviour, null); }
                //    catch (Exception e)
                //    { Debug.LogError(e); }
                //}
            }
            #endregion

            #region Sync params
            if (changedNetworksParam.Count > 0)
            {
                List<byte[]> changes = new List<byte[]>();
                foreach (var nObj in changedNetworksParam)
                {
                    if (!nObj.IsMirror)
                    {
                        byte[] data = nObj.GetChangeNetParamsData();
                        if (data != null)
                            changes.Add(data);
                    }
                }
                changedNetworksParam.Clear();

                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    bw.Write((ushort)changes.Count);
                    foreach (var change in changes)
                    {
                        bw.Write(change.Length);
                        bw.Write(change);
                    }
                    SendPakcet(10/*SyncNetParams*/, ms.ToArray());
                }
            }
            #endregion

            #region Ping
            timer_PingSyncFPS += UnityEngine.Time.deltaTime;
            if (timer_PingSyncFPS > (500f / 1000f))
            {
                timer_PingSyncFPS = 0;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write(LocalTime);
                    }
                    SendPakcet(12/*Ping*/, ms.ToArray());
                }
            }
            #endregion
            #region Output Packets
            if (outputBuffer.Count > 0)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((ushort)outputBuffer.Count);
                        foreach (var i in outputBuffer)
                        {
                            bw.Write(i.Length);
                            bw.Write(i);
                        }
                        outputBuffer.Clear();
                        var data = ms.ToArray();
                        OutputBytes += data.Length;

                        if (IsSandBox)
                        {
                            VirtualGameServerHandler.Instance.InjectIncomeByte(MyPlayerId, data);
                        }
                    }
                }
            }
            #endregion

            if (Input.GetKeyDown(KeyCode.G))
            {
                rewind_data = Snapshot();
            }
            if (Input.GetKeyDown(KeyCode.H))
            {
                Clear();
            }
            if (Input.GetKeyDown(KeyCode.J))
            {
                LoadServerSnapshot(rewind_data);
            }

            autoSnapshot += UnityEngine.Time.deltaTime;

            //if (autoSnapshot > 5)
            //{
            //    autoSnapshot = 0;
            //    SnapshotClass snapshotClass = new SnapshotClass();
            //    snapshotClass.Time = Time;
            //    snapshotClass.data = Snapshot();
            //    rewind_snapshots.Add(snapshotClass);
            //}
        }

        private List<IncomeBytes> incomeBytesBuffer_inQuery = new List<IncomeBytes>();



        float rawPing;
        float rawPing2;
        float rawPing3;

        bool rewinding;

        public void OnIncomeBytes_fromNetwork(byte[] bytes)
        {
            if (!rewinding)
                OnIncomeBytes(bytes);
        }
        public void OnIncomeBytes(byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    double time = br.ReadDouble();
                    int count = br.ReadUInt16();

                    if (!rewinding)
                        rewind_incomeBytes.Add(new RewindIncomeBytes() { data = bytes, Time = time });

                    if (LastTime < time)
                        LastTime = time;

                    for (int i = 0; i < count; i++)
                    {
                        byte type = br.ReadByte();
                        byte[] data = br.ReadBytes(br.ReadInt32());
                        if (type == 13 || type == 8 || type == 20)//
                            IncomeActionBytes(type, data, time);
                        else
                            incomeBytesBuffer_inQuery.Add(new IncomeBytes() { Data = data, Time = time, Type = type });
                    }
                }
            }
        }
        private void IncomeActionBytes(byte type, byte[] bytes, double Time)
        {
            InputBytes += bytes.Length + 10;

            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    switch (type)
                    {
                        case 1://InitSnapshot
                            {
                                MyPlayerId = br.ReadUInt32();
                                byte[] payloadData = br.ReadBytes(br.ReadInt32());
                                LoadSnapshot(payloadData);
                            }
                            break;
                        case 8://Time
                            {
                                double t = br.ReadDouble();
                                if (LastTime < t)
                                    LastTime = t;
                            }
                            break;
                        case 13://Pong
                            {
                                float t = br.ReadSingle();
                                rawPing = (LocalTime - t) * 1000f;

                                rawPing = Mathf.Max(LagPing, rawPing);

                                // pingCurve.AddValue(LocalTime, rawPing);
                            }
                            break;
                        case 11://NetInstantiate
                            {
                                uint id = br.ReadUInt32();
                                int resourceHashAddress = br.ReadInt32();
                                double createTime = br.ReadDouble();

                                Vector3 position = br.ReadVector3();
                                Vector3 roation = br.ReadVector3();

                                int uniqueId = br.ReadInt32();
                                bool autoOwner = br.ReadBoolean();
                                float timeOut = br.ReadSingle();
                                uint playerId = br.ReadUInt32();

                                CreateNetObject(id, resourceHashAddress, createTime, position, roation, uniqueId, playerId);
                            }
                            break;
                        case 3://Enter User
                            {
                                if (!players_playerId.TryGetValue(MyPlayerId, out Player player))
                                {
                                    player = new Player();
                                    player.Id = br.ReadUInt32();
                                    player.AccountId = br.ReadString();

                                    players_playerId.Add(player.Id, player);
                                    players_accId.Add(player.AccountId, player);
                                }
                                if (player.Id == MyPlayerId)
                                    player.IsMe = true;
                            }
                            break;
                        case 20://NetParam Sync
                            {
                                uint id = br.ReadUInt32();

                                if (idToNetObjects.TryGetValue(id, out NetworkObject networkObject))
                                {
                                    byte[] data = br.ReadBytes(br.ReadInt32());

                                    networkObject.SetNetParamData(data, Time);

                                    if (networkObject.TargetMirror != null)
                                        networkObject.TargetMirror.SetNetParamData(data, Time);
                                }

                                //double time = br.ReadDouble();
                                //int changes = br.ReadUInt16();
                                //for (int j = 0; j < changes; j++)
                                //{
                                //    int lenght = br.ReadUInt16();

                                //    NetParamSync(player, time, br2.ReadBytes(lenght));
                                //}
                            }
                            break;
                        case 15://RPC
                            {
                                GetRPCData(br.ReadUInt32(), br.ReadBytes(br.ReadInt32()));
                            }
                            break;
                    }
                }
            }
        }
        private NetworkObject CreateNetObject(uint id, int resourceHashAddress, double createTime, Vector3 position, Vector3 roation, int uniqueId, uint playerId)
        {
            NetworkObject result = null;
            if (hashToResourceAddress.TryGetValue(resourceHashAddress, out string address))
            {
                NetworkObject sourceObject;

                if (resourceAddressToSourceObject.ContainsKey(address))
                    sourceObject = resourceAddressToSourceObject[address];
                else
                {
                    sourceObject = Resources.Load<NetworkObject>(address);
                    resourceAddressToSourceObject.Add(address, sourceObject);
                }


                if (sourceObject != null)
                {
                    NetworkObject c = Instantiate(sourceObject, position, Quaternion.Euler(roation));
                    c.Owner = players_playerId[playerId];
                    c.UniqueId = uniqueId;
                    c.Id = id;
                    c.CreateTime = createTime;
                    c.name = $"{sourceObject.name} {c.Id}";
                    result = c;
                    //c.gameObject.SetActive(true);
                    RegisterNetObject(c);

                    if (IsMirrorMode && c.Owner != null && c.Owner.IsMe)//CreateMirrorObject
                    {
                        NetworkObject c2 = Instantiate(sourceObject, position, Quaternion.Euler(roation));
                        c2.Owner = c.Owner;
                        c2.UniqueId = uniqueId;
                        c2.Id = id;
                        c2.IsMirror = true;
                        c2.CreateTime = createTime;

                        c2.name = $"{sourceObject.name} {c2.Id}_mirror";
                        c.TargetMirror = c2;
                        //c2.gameObject.SetActive(true);

                        RegisterNetObject(c2);
                    }
                }
                else
                {
                    Debug.LogError($"Not found resource ({address})");
                }
            }
            else
            {
                Debug.LogError($"Not found resource hash ({resourceHashAddress})");
            }

            return result;
        }

        private void GetRPCData(uint playerId, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    uint ObjectId = br.ReadUInt32();
                    int methodHashName = br.ReadInt32();
                    byte rpcMode = br.ReadByte();

                    //string methodName;//= br.ReadString();
                    if (idToNetObjects.TryGetValue(ObjectId, out NetworkObject networkObject))
                    {
                        List<object> _params = br.ReadParams();
                        object[] aP = _params.ToArray();
                        _params.Insert(0, players_playerId[playerId]);
                        object[] bP = _params.ToArray();


                        if (networkObject.hash_netObjectMethods.TryGetValue(methodHashName, out NetObject_MethodClass2 netObject_MethodClass2))
                        {
                            foreach (var i in netObject_MethodClass2.fieldInfos)
                            {
                                if (i.GetParameters().FirstOrDefault().ParameterType.Name == "Player")
                                {
                                    i.Invoke(netObject_MethodClass2.monoBehaviour, bP);
                                }
                                else
                                {
                                    i.Invoke(netObject_MethodClass2.monoBehaviour, aP);

                                }
                            }
                        }
                    }

                }
            }
        }
        public void RegisterNetObject(NetworkObject netObject)
        {
            if (!netObject.IsMirror)
                idToNetObjects.Add(netObject.Id, netObject);

            Instance.netObjects.Add(netObject);
            Instance.myNetObjects.Add(netObject);

            var items = netObject.GetComponentsInChildren<MonoBehaviour>().ToList();
            foreach (var item in items)
            {
                if (item != null)
                {
                    var selfItems = item.GetComponentsInChildren<MonoBehaviour>().ToList();
                    foreach (var method in item.GetType()
                        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Default | BindingFlags.NonPublic).ToList())
                    {
                        var f2 = method.GetCustomAttribute<NetFixedUpdate>(true);
                        if (f2 != null)
                        {
                            var netObject_MethodClass = new NetObject_MethodClass();
                            netObject_MethodClass.monoBehaviour = item;
                            netObject_MethodClass.fieldInfo = method;
                            netObject_MethodClass.Order = f2.Order;
                            netFixedUpdateMethods.Add(netObject_MethodClass);
                            netFixedUpdateMethods = netFixedUpdateMethods.OrderByDescending(i => i.Order).ToList();

                        }

                        var f3 = method.GetCustomAttribute<NetViewUpdate>(true);
                        if (f3 != null)
                        {
                            var netObject_MethodClass = new NetObject_MethodClass();
                            netObject_MethodClass.monoBehaviour = item;
                            netObject_MethodClass.fieldInfo = method;
                            netObject_MethodClass.Order = f3.Order;

                            netUpdateMethods.Add(netObject_MethodClass);
                            netUpdateMethods = netUpdateMethods.OrderByDescending(i => i.Order).ToList();

                        }
                    }
                }
            }
        }
        public Player GetPlayer(string accountId)
        {
            if (Instance.players_accId.TryGetValue(accountId, out Player _info))
                return _info;
            return null;
        }
        public Player GetPlayer(uint PlayerId)
        {
            if (Instance.players_playerId.TryGetValue(PlayerId, out Player _info))
                return _info;

            return null;
        }
        public void NetInstantiate(NetworkObject source, Vector3 position, Quaternion rotation,
            int uniqueId = 0, bool autoOwner = false, float timeout = 0)
        {

            Vector3 rot = rotation.eulerAngles;

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(source.ResourceHashAddress);

                    bw.Write(position);
                    bw.Write(rot);

                    bw.Write(uniqueId);

                    bw.Write(autoOwner);
                    bw.Write(timeout);

                    SendPakcet(11/* Instance */, ms.ToArray());
                }
            }
        }
        public void SendPakcet(byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(type);
                    bw.Write(ServerTime);
                    bw.Write(data.Length);
                    bw.Write(data);
                }
                outputBuffer.Add(ms.ToArray());
            }
        }

        public void NetDestroy(NetworkObject networkObject)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(networkObject.Id);
                    SendPakcet(12/* NetDestroy */, ms.ToArray());
                }
            }
        }

        public byte[] Snapshot()
        {
            byte[] data = VirtualGameServerHandler.Instance.gameSession.Snapshot();
            Debug.Log("Snapshot size " + Util.FormatBytes(data.Length));
            return data;
        }
        public void LoadServerSnapshot(byte[] data)
        {
            VirtualGameServerHandler.Instance.LoadSnapshot(data);
        }
        public void Clear()
        {
            foreach (var nO in netObjects)
            {
                if (nO.gameObject)
                    Destroy(nO.gameObject);

                if (nO.TargetMirror)
                    Destroy(nO.TargetMirror.gameObject);
            }
            netObjects.Clear();
            myNetObjects.Clear();
            netUpdateMethods.Clear();
            netFixedUpdateMethods.Clear();

            players_accId.Clear();
            players_playerId.Clear();
            idToNetObjects.Clear();

        }
        public void LoadSnapshot(byte[] data)
        {
            Clear();
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    int type = br.ReadByte();

                    Time = br.ReadDouble();
                    TimeView = Time;
                    LastTime = Time;

                    int SendRate = br.ReadInt32();

                    uint nextGenerateObjectId = br.ReadUInt32();


                    int players = br.ReadInt32();
                    for (int c = 0; c < players; c++)
                    {
                        Player player = new Player();
                        player.Id = br.ReadUInt32();
                        player.AccountId = br.ReadString();
                        player.EnterTime = br.ReadDouble();
                        if (MyPlayerId == player.Id)
                            player.IsMe = true;

                        if (!players_playerId.ContainsKey(player.Id))
                        {
                            players_playerId.Add(player.Id, player);
                            players_accId.Add(player.AccountId, player);
                        }
                    }

                    int netObjects = br.ReadInt32();
                    for (int c = 0; c < netObjects; c++)
                    {
                        uint id = br.ReadUInt32();
                        int ResourceHashAddress = br.ReadInt32();
                        double CreateTime = br.ReadDouble();
                        Vector3 position = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        Vector3 rotation = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                        int uniqueId = br.ReadInt32();
                        bool AutoOwner = br.ReadBoolean();
                        float TimeOut = br.ReadSingle();
                        uint playerId = br.ReadUInt32();

                        var netObject = CreateNetObject(id, ResourceHashAddress, CreateTime, position, rotation, uniqueId, playerId);

                        int paramDataLenght = br.ReadInt32();
                        if (paramDataLenght > 0)
                        {
                            byte[] bytes = br.ReadBytes(paramDataLenght);

                            if (netObject != null)
                            {
                                netObject.SetNetParamData(bytes, CreateTime);
                                if (netObject.IsMirror)
                                    netObject.TargetMirror.SetNetParamData(bytes, CreateTime);
                            }
                        }
                    }
                }
            }

            Debug.Log("Load Client snapshot");
        }

        public void RewindBegin(float duration)
        {
            rewinding = true;
        }
        public void RewindReplay()
        {
            rewinding = true;
        }
        public void RewindEnd()
        {
            rewinding = false;
        }

        public class SnapshotClass
        {
            public double Time;
            public byte[] data;
        }
        public class RewindIncomeBytes
        {
            public double Time;
            public byte[] data;
        }
    }
    public class IncomeBytes
    {
        public byte Type { get; set; }
        public double Time { get; set; }
        public byte[] Data { get; set; }
    }
}
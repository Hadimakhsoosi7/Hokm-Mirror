using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Tetra.Moudule.Cluster;
using UnityEngine;

namespace Tetra.GameNetwork.General.Core.ServerSide
{
    [System.Serializable()]
    public class SGameSession
    {
        public float ClusterSize = 200;
        public int SendRateMs = 100;
        public double Time { get; set; }
        public World World { get; private set; }
        private List<SPlayer> playersList = new List<SPlayer>();
        private ConcurrentDictionary<string, SPlayer> accountId_players = new ConcurrentDictionary<string, SPlayer>();
        private ConcurrentDictionary<uint, SPlayer> id_players = new ConcurrentDictionary<uint, SPlayer>();

        private ConcurrentDictionary<uint, SNetworkObject> networkObjects = new ConcurrentDictionary<uint, SNetworkObject>();
        private List<SNetworkObject> changednetworkObjectsParams = new List<SNetworkObject>();
        private readonly object lockObj = new object();
        private uint playerIdGenerator { get; set; }
        public uint NextNetworkObjectId { get; private set; }

        public void Init()
        {
            World = new World();
            TimeLoop();
            SyncParamLoop();
        }
        private async void TimeLoop()
        {
            while (true)
            {
                await Task.Delay(100);
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write(Time);
                        CastData(8/*SyncTime*/, ms.ToArray());
                    }
                }
            }
        }
        public async void SyncParamLoop()
        {
            while (true)
            {
                await Task.Delay(20);
                if (changednetworkObjectsParams.Count > 0)
                {
                    foreach (var netObject in changednetworkObjectsParams)
                    {
                        byte[] data = netObject.ChangesNetParams_Data();
                        if (data != null)
                        {
                            using (MemoryStream ms = new MemoryStream())
                            {
                                using (BinaryWriter bw = new BinaryWriter(ms))
                                {
                                    bw.Write(netObject.Id);
                                    bw.Write(data.Length);
                                    bw.Write(data);
                                }

                                byte[] nBytes = ms.ToArray();
                                CastData(20, nBytes);
                            }
                        }
                    }
                    changednetworkObjectsParams.Clear();
                }
            }
        }
        private void InternalGroupPacketByte(SPlayer player, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    int count = br.ReadUInt16();
                    for (int i = 0; i < count; i++)
                    {
                        InternalPacketByte(player, br.ReadBytes(br.ReadInt32()));
                    }
                }
            }
        }
        private void InternalPacketByte(SPlayer player, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    byte type = br.ReadByte();
                    double serverTime = br.ReadDouble();

                    InternalPakcetAction(player, type, serverTime, br.ReadBytes(br.ReadInt32()));

                }
            }
        }
        private void InternalPakcetAction(SPlayer player, byte type, double time, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    switch (type)
                    {
                        case 11://NetInstantiate
                            {
                                Action_NetInstantiate(player, data);
                            }
                            break;
                        case 13://DestroyObject
                            {
                            }
                            break;
                        case 14://AllocateObject
                            {
                            }
                            break;
                        case 15://RPC
                            Action_NetRPC(player, data);
                            break;
                        case 10://NetParam Sync
                            {
                                int changes = br.ReadUInt16();
                                for (int j = 0; j < changes; j++)
                                {
                                    player.SyncParam(br.ReadBytes(br.ReadInt32()), time);
                                }
                            }
                            break;
                        case 12://PingCallback
                            {
                                using (MemoryStream ms2 = new MemoryStream())
                                {
                                    using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                    {
                                        float t = br.ReadSingle();
                                        bw2.Write(t);
                                    }
                                    CastData(player, 13/*Pong*/, ms2.ToArray());
                                }
                            }
                            break;
                    }
                }
            }
        }
        public uint GenerateNetworkId()
        {
            lock (lockObj)
            {
                NextNetworkObjectId++;
                return NextNetworkObjectId;
            }
        }
        public void NetInstantiate(
        SPlayer player, int resourceHash,
        Vector3 position, Vector3 rotation, int uniqueId, bool autoOwner, float timeOut)
        {
            var networkObject = CreateNetObject(GenerateNetworkId(), player, resourceHash, Time, position, rotation, uniqueId, autoOwner, timeOut);

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(networkObject.Id);
                    bw.Write(networkObject.ResourceHashAddress);
                    bw.Write(networkObject.CreateTime);

                    bw.Write(position);
                    bw.Write(rotation);

                    bw.Write(uniqueId);
                    bw.Write(networkObject.AutoOwner);
                    bw.Write(networkObject.TimeOut);

                    if (networkObject.Owner != null)
                        bw.Write(networkObject.Owner.Id);
                    else
                        bw.Write((uint)0);
                }
                networkObject.SendToAll(11/*NetInstantiate*/ , ms.ToArray());
                //CastData(position, 11/*NetInstantiate*/, ms.ToArray());
            }
        }

        private SNetworkObject CreateNetObject(uint objectId, SPlayer owner, int resourceHash, double CreateTime, Vector3 position, Vector3 rotation, int uniqueId, bool autoOwner, float timeOut)
        {
            SNetworkObject netObject = new SNetworkObject();

            netObject.Id = objectId;
            netObject.GameSession = this;
            netObject.ResourceHashAddress = resourceHash;
            netObject.Position = position;
            netObject.Rotation = rotation;
            netObject.TimeOut = timeOut;
            netObject.UniqueId = uniqueId;
            netObject.AutoOwner = autoOwner;
            netObject.CreateTime = CreateTime;
            netObject.Owner = owner;
            netObject.Radius = 1;
            netObject.WorldObject = World.CreateSphere(position, netObject.Radius);
            netObject.WorldObject.Tag = netObject;

            owner.ownedNetworkObjects.TryAdd(netObject.Id, netObject);
            networkObjects.TryAdd(netObject.Id, netObject);

            return netObject;
        }

        public uint GeneratePlayerId()
        {
            lock (lockObj)
            {
                playerIdGenerator++;
                return playerIdGenerator;
            }
        }
        public SPlayer GetPlayer(string id)
        {
            if (accountId_players.TryGetValue(id, out SPlayer p))
                return p;
            else
                return null;
        }
        public SPlayer EnterPlayer(SPlayer player)
        {
            if (accountId_players.TryAdd(player.AccountId, player))
            {
                player.EnterTime = Time;
                playersList.Add(player);
                id_players.TryAdd(player.Id, player);
                player.ViewSphere = World.CreateSphere(player.ViewPoint, player.ViewRadius, 0);
                SendSnapshot(player);

                //using (MemoryStream ms = new MemoryStream())
                //{
                //    using (BinaryWriter bw = new BinaryWriter(ms))
                //    {
                //        bw.Write(player.Id);
                //        bw.Write(player.AccountId);
                //    }
                //    CastData(player.ViewPoint, 3/*EnterUser*/, ms.ToArray());
                //}

                return player;
            }
            return null;
        }
        public void SendSnapshot(SPlayer player)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(player.Id);//PlayerId

                    byte[] snapshotData = Snapshot(player.ViewPoint, player.ViewRadius);
                    bw.Write(snapshotData.Length);
                    bw.Write(snapshotData);
                }
                //Send Snapshot
                CastData(player, 1/*InitSnapshot*/, ms.ToArray());
            }
        }
        public void ExitPlayer(SPlayer player)
        {
            accountId_players.TryRemove(player.AccountId, out SPlayer p);
            playersList.Remove(player);

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(player.Id);
                    bw.Write(player.AccountId);
                }

                CastData(4/*ExitPlayer*/, ms.ToArray());
            }
        }
        public void OnData(uint playerId, byte[] bytes)
        {
            if (id_players.TryGetValue(playerId, out ServerSide.SPlayer p))
                InternalGroupPacketByte(p, bytes);
        }
        private void Action_NetRPC(SPlayer player, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    uint objectId = br.ReadUInt32();
                    int methodHashName = br.ReadInt32();
                    byte rpcMode = br.ReadByte();

                    if (networkObjects.TryGetValue(objectId, out SNetworkObject networkObject))
                        networkObject.Action_RPC(player, rpcMode, methodHashName, bytes);
                }

            }
        }
        private void Action_NetInstantiate(SPlayer player, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    int resourceHash = br.ReadInt32();

                    Vector3 position = br.ReadVector3();
                    Vector3 rotation = br.ReadVector3();

                    int uniqueId = br.ReadInt32();

                    bool autoOwner = br.ReadBoolean();
                    float timeOut = br.ReadSingle();

                    NetInstantiate(player, resourceHash, position, rotation, uniqueId, autoOwner, timeOut);
                }
            }
        }

        private void CastData(Vector3 point, byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(Time);
                    bw.Write((ushort)1);

                    bw.Write(type);
                    bw.Write(data.Length);
                    bw.Write(data);

                    byte[] resultData = ms.ToArray();

                    lock (lockObj)
                        foreach (var player in playersList.Where(i => Vector3.Distance(point, i.ViewPoint) < i.ViewRadius))
                            player.SendData(resultData);
                }
            }
        }
        private void CastData(byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(Time);
                    bw.Write((ushort)1);

                    bw.Write(type);
                    bw.Write(data.Length);
                    bw.Write(data);

                    byte[] resultData = ms.ToArray();

                    lock (lockObj)
                        foreach (var player in playersList)
                            player.SendData(resultData);
                }
            }
        }
        private void CastData(SPlayer player, byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(Time);
                    bw.Write((ushort)1);

                    bw.Write(type);
                    bw.Write(data.Length);
                    bw.Write(data);

                    byte[] resultData = ms.ToArray();

                    player.SendData(resultData);
                }
            }
        }

        public byte[] Snapshot()
        {
            return Snapshot(Vector3.zero, 999999999);
        }
        public byte[] Snapshot(Vector3 point, float radius)
        {
            var networkObjects = World.SphereCastAll(point, radius, 255).Select(i => (SNetworkObject)i.Tag).ToList();
            var players = networkObjects.Select(i => i.Owner).Distinct().ToList();
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write((byte)0);//type

                    bw.Write(Time);//EnterTime
                    bw.Write(SendRateMs);//Send rate
                    bw.Write(NextNetworkObjectId);

                    bw.Write(players.Count);
                    foreach (var player in players)
                    {
                        bw.Write(player.Id);
                        bw.Write(player.AccountId);
                        bw.Write(player.EnterTime);
                    }

                    bw.Write(networkObjects.Count);
                    foreach (var netObject in networkObjects)
                    {
                        bw.Write(netObject.Id);
                        bw.Write(netObject.ResourceHashAddress);
                        bw.Write(netObject.CreateTime);

                        bw.Write(netObject.Position.x);
                        bw.Write(netObject.Position.y);
                        bw.Write(netObject.Position.z);

                        bw.Write(netObject.Rotation.x);
                        bw.Write(netObject.Rotation.y);
                        bw.Write(netObject.Rotation.z);

                        bw.Write(netObject.UniqueId);
                        bw.Write(netObject.AutoOwner);

                        bw.Write(netObject.TimeOut);

                        if (netObject.Owner != null)
                            bw.Write(netObject.Owner.Id);
                        else
                            bw.Write((uint)0);

                        byte[] netParamData = netObject.NetParams_Data();

                        int netParamsDataLenght = 0;
                        if (netParamData != null)
                            netParamsDataLenght = netParamData.Length;

                        bw.Write(netParamsDataLenght);
                        if (netParamsDataLenght > 0)
                            bw.Write(netParamData);
                    }
                }

                return ms.ToArray();
            }
        }

        public void LoadSnapshot(byte[] data)
        {
            Clear();
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    byte type = br.ReadByte();
                    Time = br.ReadDouble();
                    int sendRate = br.ReadInt32();
                    NextNetworkObjectId = br.ReadUInt32();

                    int playerCount = br.ReadInt32();
                    for (int c = 0; c < playerCount; c++)
                    {
                        SPlayer player = new SPlayer();
                        player.Id = br.ReadUInt32();
                        player.AccountId = br.ReadString();
                        player.EnterTime = br.ReadDouble();

                        if (!id_players.ContainsKey(player.Id))
                        {
                            id_players.TryAdd(player.Id, player);
                            accountId_players.TryAdd(player.AccountId, player);
                            playersList.Add(player);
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

                        id_players.TryGetValue(playerId, out SPlayer ownerPlayer);

                        var netObject = CreateNetObject(id, ownerPlayer, ResourceHashAddress, CreateTime, position, rotation, uniqueId, AutoOwner, TimeOut);

                        int paramDataLenght = br.ReadInt32();
                        if (paramDataLenght > 0)
                        {
                            byte[] bytes = br.ReadBytes(paramDataLenght);

                            netObject?.SetNetParamData(Time, bytes);
                        }
                    }
                }
            }
        }

        public void AddToChangeParam(SNetworkObject sNetworkObject)
        {
            if (!changednetworkObjectsParams.Contains(sNetworkObject))
                changednetworkObjectsParams.Add(sNetworkObject);
        }

        public void Clear()
        {
            NextNetworkObjectId = 0;
            accountId_players.Clear();
            playersList.Clear();
            id_players.Clear();
            networkObjects.Clear();
            World.Clear();
        }

    }
}
using UnityEngine;
using System.Collections.Concurrent;
using System.IO;
using Tetra.Data;
using System.Collections.Generic;
using System;
using Tetra.Core;
using Tetra.Moudule.Cluster;

namespace Tetra.GameNetwork.General.Core.ServerSide
{

    public class SNetParam
    {
        public object Value { get; set; }
        public double UpdateTime { get; set; }
        public int HashAddress { get; set; }
    }
    [System.Serializable()]
    public class SNetworkObject
    {
        public SGameSession GameSession { get; set; }
        public uint Id { get; set; }
        public int ResourceHashAddress { get; set; }
        public int UniqueId { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Rotation { get; set; }
        public float Radius { get; set; }
        public float TimeOut { get; set; }
        public bool AutoOwner { get; set; }
        public World.Sphere WorldObject { get; set; }
        public SPlayer Owner { get; set; }
        public double CreateTime { get; set; }
        private Dictionary<int, SNetParam> netParams = new Dictionary<int, SNetParam>();

        private List<SNetParam> updatedParams = new List<SNetParam>();

        const int PositionHash = 134108999;
        const int RotaionHash = 992657573;

        public void UpdateParam(int paramHash, object value, double time)
        {
            if (!netParams.TryGetValue(paramHash, out SNetParam netParam))
            {
                netParam = new SNetParam();
                netParams.Add(paramHash, netParam);
            }
            netParam.Value = value;
            netParam.UpdateTime = time;
            netParam.HashAddress = paramHash;

            if (paramHash == PositionHash)
                Position = (Vector3)value;
            else
            if (paramHash == RotaionHash)
                Rotation = ((Quaternion)value).eulerAngles;

            if (!updatedParams.Contains(netParam))
                updatedParams.Add(netParam);

            GameSession.AddToChangeParam(this);
        }

        public byte[] ChangesNetParams_Data()
        {
            int updates = updatedParams.Count;
            if (updates == 0)
                return null;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    //bw.Write(Id);
                    bw.Write((ushort)updates);
                    foreach (var values in updatedParams)
                        WriteKeyPair(bw, values);
                }
                updatedParams.Clear();
                return ms.ToArray();
            }
        }
        public byte[] NetParams_Data()
        {
            int _params = netParams.Count;

            if (_params == 0)
                return null;

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    //bw.Write(Id);
                    bw.Write((ushort)_params);
                    foreach (var p in netParams.Values)
                        WriteKeyPair(bw, p);
                }

                return ms.ToArray();
            }
        }

        private void WriteKeyPair(BinaryWriter bw, SNetParam change)
        {
            bw.Write(change.HashAddress);
            bw.Write(change.UpdateTime);
            bw.Write(change.Value);
        }

        internal void SetNetParamData(double serverTime, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    ushort changes = br.ReadUInt16();
                    for (int i = 0; i < changes; i++)
                    {
                        int fieldHashAddress = br.ReadInt32();
                        double updateTime = br.ReadDouble();
                        if (!netParams.TryGetValue(fieldHashAddress, out SNetParam field))
                        {
                            field = new SNetParam() { HashAddress = fieldHashAddress, UpdateTime = updateTime };
                            netParams.Add(fieldHashAddress, field);
                        }
                        byte type = br.ReadByte();
                        object value;
                        switch (type)
                        {
                            case 0://Null
                                value = null;
                                break;
                            case 1://Single
                                value = br.ReadSingle();
                                break;
                            case 2://Int32
                                value = br.ReadInt32();
                                break;
                            case 3://UInt32
                                value = br.ReadUInt32();
                                break;
                            case 4://Boolean
                                value = br.ReadBoolean();
                                break;
                            case 5://String
                                value = br.ReadUtf8String();
                                break;
                            case 6://Vector3
                                value = br.ReadVector3();
                                break;
                            case 7://Vector2
                                value = br.ReadVector2();
                                break;
                            case 8://Double
                                value = br.ReadDouble();
                                break;
                            case 9://Int64
                                value = br.ReadUInt64();
                                break;
                            case 10://Int16
                                value = br.ReadInt16();
                                break;
                            case 11://Byte
                                value = br.ReadByte();
                                break;
                            case 12://FlexData
                                value = FlexData.Parse(br.ReadString());
                                break;
                            case 13://Quaternion
                                value = br.ReadQuaternion();
                                break;
                            default:
                                value = null;
                                break;
                        }

                        field.Value = value;
                    }
                }
            }
        }

        public void Action_RPC(SPlayer caller, byte mode, int methodHashName, byte[] rpcData)
        {
            using (var ms = new MemoryStream())
            {
                using (var br = new BinaryWriter(ms))
                {
                    br.Write(Id);//ObjectId
                    br.Write(methodHashName);//MethodName
                    br.Write(caller.Id);//PlayerId
                    br.Write(mode);//Send mode

                    br.Write(rpcData.Length);
                    br.Write(rpcData);

                    switch (mode)
                    {
                        case 0://Send to all
                            SendToAll(15/*RPC*/, ms.ToArray());
                            break;
                        case 1:// Send to owner
                            SendToOwner(15/*RPC*/, ms.ToArray());
                            break;
                        default:
                            break;
                    }
                }
            }
        }


        public void SendToOwner(byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(GameSession.Time);
                    bw.Write((ushort)1);

                    bw.Write(type);
                    bw.Write(data.Length);
                    bw.Write(data);

                    byte[] resultData = ms.ToArray();
                    Owner?.SendData(resultData);
                }
            }
        }
        public void SendToAll(byte type, byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(GameSession.Time);
                    bw.Write((ushort)1);

                    bw.Write(type);
                    bw.Write(data.Length);
                    bw.Write(data);

                    byte[] resultData = ms.ToArray();

                    Owner?.SendData(resultData);
                    foreach (var contact in WorldObject.Contacts)
                    {
                        if (contact.Tag is SPlayer player)
                            player.SendData(data);
                    }
                }
            }
        }
    }

}
using UnityEngine;
using System.Collections.Concurrent;
using Tetra.Data;
using System.IO;
using Tetra.Core;
using Tetra.Moudule.Cluster;

namespace Tetra.GameNetwork.General.Core.ServerSide
{
    [System.Serializable]
    public class SPlayer
    {
        public uint Id { get; set; }
        public string AccountId { get; set; }
        public double EnterTime { get; set; }

        public ConcurrentDictionary<uint, SNetworkObject> ownedNetworkObjects = 
            new ConcurrentDictionary<uint, SNetworkObject>();
        //public ConcurrentDictionary<uint, SPlayer> seenPlayers = 
        //    new ConcurrentDictionary<uint, SPlayer>();

        public Vector3 ViewPoint { get; set; }
        public World.Sphere ViewSphere { get; set; }

        public float ViewRadius { get; set; }
        public SGameSession GameSession { get; set; }
        public void SendData(byte[] data)
        {
            if (Id == GameNetworkHandler.Instance.MyPlayerId)
                GameNetworkHandler.Instance.OnIncomeBytes_fromNetwork(data);
        }
        public void SyncParam(byte[] data, double time)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    uint netObjectId = br.ReadUInt32();

                    if (ownedNetworkObjects.TryGetValue(netObjectId, out SNetworkObject networkObject))
                    {
                        int fields = br.ReadUInt16();

                        for (int j = 0; j < fields; j++)
                        {
                            int hashAddress = br.ReadInt32();
                            object value = br.ReadObject();
                            networkObject.UpdateParam(hashAddress, value, time);
                        }
                    }
                }
            }
        }
    }

}
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using Tetra.Data;

namespace Tetra.GameNetwork.General
{
    [System.Serializable()]
    public class Player
    {
        public uint Id { get; set; }
        public int Ping { get; set; }
        public string AccountId { get; set; }
        public double EnterTime { get; set; }

        public bool IsMe { get; set; }

        public List<NetworkObject> NetObjects { get; set; }
    }
}
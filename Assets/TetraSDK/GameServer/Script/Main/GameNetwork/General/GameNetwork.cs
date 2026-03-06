using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Tetra;
using System;
using Tetra.GameNetwork.General.Core;

namespace Tetra.GameNetwork.General
{
    public static class GameNetwork
    {
        public static double Time { get { return GameNetworkHandler.Time; } }
        public static float DeltaTime { get { return GameNetworkHandler.DeltaTime; } }
        public static bool RewindPlaying { get; set; }
        public static float ViewSize
        {
            get; set;
        }
        public static Vector3 ViewPosition
        {
            get; set;
        }
        public static int Ping { get { return (int)GameNetworkHandler.Ping; } }
        public static long NetworkUsage { get { return GameNetworkHandler.OutputBytes + GameNetworkHandler.InputBytes; } }
        public static long NetworkInBytes { get { return GameNetworkHandler.InputBytes; } }
        public static long NetworkOutBytes { get { return GameNetworkHandler.OutputBytes; } }

        public static Player GetPlayer(string accountId)
        {
            return GameNetworkHandler.Instance.GetPlayer(accountId);
        }
        public static Player GetPlayer(uint PlayerId)
        {
            return GameNetworkHandler.Instance.GetPlayer(PlayerId);
        }
        public static void Instantiate(NetworkObject source,
            int uniqueId = 0, bool autoOwner = false, float timeout = 0)
        {
            GameNetworkHandler.Instance.NetInstantiate(source, source.transform.position, source.transform.rotation, uniqueId, autoOwner, timeout);
        }
        public static void Instantiate(NetworkObject source, Vector3 position,
            int uniqueId = 0, bool autoOwner = false, float timeout = 0)
        {
            GameNetworkHandler.Instance.NetInstantiate(source, position, source.transform.rotation, uniqueId, autoOwner, timeout);
        }
        public static void Instantiate(NetworkObject source, Vector3 position, Quaternion rotation,
        int uniqueId = 0, bool autoOwner = false, float timeout = 0)
        {
            GameNetworkHandler.Instance.NetInstantiate(source, position, rotation, uniqueId, autoOwner, timeout);
        }

        public static void RewindBegin(float duration)
        {

        }
        public static void RewindEnd()
        {

        }


    }
}
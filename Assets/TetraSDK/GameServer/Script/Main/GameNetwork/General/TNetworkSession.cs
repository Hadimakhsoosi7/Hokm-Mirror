using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Tetra
{
    public class TNetworkSession //: TNetworkBase
    {
      //  public List<TNetworkObject> NetworkObjects { get; set; }
       // public List<TNetworkPlayer> Players { get; set; }
        public float Time { get; set; }


        public static void NetCall(string MethodName, params object[] _params)
        {
        }

        public static void NetInstantiate(string ResourceAddress, Vector3 Position, Quaternion Rotation)
        {

        }
        //public static void NetAttackOwner(TNetworkObject networkObject)
        //{

        //}
        //public static void NetDestroy(TNetworkObject networkObject)
        //{

        //}
        public virtual void OnStartSession()
        {

        }
    }
}
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Tetra.Core;
using Tetra.Data;
using Tetra.GameNetwork.General.Core;
using UnityEngine;

namespace Tetra.GameNetwork.General
{
    [System.Serializable]
    [DisallowMultipleComponent]
    public sealed class NetworkObject : NetBase
    {
        public bool AutoOwner { get; set; }
        public int UniqueId { get; set; }
        public uint Id { get; set; }
        internal bool IsMirror { get; set; }
        public double CreateTime { get; set; }
        internal NetworkObject TargetMirror { get; set; }

        public bool active
        {
            get { return GetBool("active", true); }
            set { SetBool("active", value); }
        }
        public Player Owner { get; set; }

        public bool IsOwner { get { return Owner != null && Owner.IsMe; } }

        public bool HasControl { get { return IsOwner && !IsMirror; } }

        public string ResourceAddress;
        public int ResourceHashAddress;

        public float TimeOut { get; set; }

        public List<NetObject_Param> networkParams = new List<NetObject_Param>();
        //private int fieldInfosCount;
        private Dictionary<int, NetObject_Param> hash_netObjectParams = new Dictionary<int, NetObject_Param>();

        internal Dictionary<int, NetObject_MethodClass2> hash_netObjectMethods = new Dictionary<int, NetObject_MethodClass2>();

        private static Dictionary<string, int> nameToHash = new Dictionary<string, int>();
        private static int NameToHash(string name)
        {
            if (!nameToHash.TryGetValue(name, out int _hash))
            {
                _hash = Util.CalculateHash(name);
                nameToHash.Add(name, _hash);
            }

            return _hash;
        }

        #region Params
        private NetObject_Param GetParam(string name, bool makeIfNull)
        {
            int hash = NameToHash(name);
            if (!hash_netObjectParams.TryGetValue(hash, out NetObject_Param _param) && makeIfNull)
            {
                _param = new NetObject_Param();
                _param.FieldHash = hash;
                networkParams.Add(_param);
                hash_netObjectParams.Add(_param.FieldHash, _param);
            }
            return _param;
        }
        private void SetParam(string name, object value)
        {

            var param = GetParam(name, true);
            if (!IsEqual(param.Value, value))
            {
                param.SetValue(value);

                if (!GameNetworkHandler.Instance.changedNetworksParam.Contains(this))
                    GameNetworkHandler.Instance.changedNetworksParam.Add(this);
            }

        }
        public void OnChangeParam(string name, Action action)
        {

        }
        public void SetBool(string name, bool value)
        {
            SetParam(name, value);
        }
        public void SetInt(string name, int value)
        {
            SetParam(name, value);
        }
        public void SetByte(string name, byte value)
        {
            SetParam(name, value);
        }
        public void SetDouble(string name, double value)
        {
            SetParam(name, value);
        }
        public void SetFloat(string name, float value)
        {
            SetParam(name, value);
        }
        public void SetVector3(string name, Vector3 value)
        {
            SetParam(name, value);
        }
        public void SetVector2(string name, Vector2 value)
        {
            SetParam(name, value);
        }
        public void SetQuaternion(string name, Quaternion value)
        {
            SetParam(name, value);
        }
        public bool GetBool(string name, bool defaultValue = false)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return defaultValue;

            return (bool)param.Value;

        }
        public int GetInt(string name, int defaultValue = 0)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return defaultValue;

            return (int)param.Value;
        }
        public byte GetByte(string name, byte defaultValue = 0)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return defaultValue;
            return (byte)param.Value;
        }

        public double GetDouble(string name, ModificationType mType = ModificationType.Raw, double defaultValue = 0)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return defaultValue;
            return (double)param.Value;
        }
        public float GetFloat(string name, ModificationType mType = ModificationType.Raw, float defaultValue = 0)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return defaultValue;
            return (float)param.Value;
        }
        public Vector3 GetVector3(string name, ModificationType mType = ModificationType.Raw)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return new Vector3();
            return (Vector3)param.Value;
        }
        public Vector2 GetVector2(string name, ModificationType mType = ModificationType.Raw)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return new Vector2();
            return (Vector2)param.Value;
        }
        public Quaternion GetQuaternion(string name, ModificationType mType = ModificationType.Raw)
        {
            var param = GetParam(name, true);
            if (param.isDefault)
                return Quaternion.identity;
            return (Quaternion)param.Value;
        }
        #endregion
        #region RPC
        /// <summary>
        /// Remote process command.
        /// </summary>
        /// <param name="methodName">Method name</param>
        public void RPC(string methodName)
        {
            RPC(methodName, NetRPCMode.ToAll, null);
        }
        /// <summary>
        /// Remote process command.
        /// </summary>
        /// <param name="methodName">Method name</param>
        /// <param name="rpcMode">Rpc type ToAll and ToOwner</param>
        public void RPC(string methodName, NetRPCMode rpcMode)
        {
            RPC(methodName, rpcMode, null);
        }
        /// <summary>
        /// Remote process command.
        /// </summary>
        /// <param name="methodName">Method name</param>
        /// <param name="rpcMode">Rpc type ToAll and ToOwner</param>
        public void RPC(string methodName, params object[] Params)
        {
            RPC(methodName, NetRPCMode.ToAll, Params);
        }
        /// <summary>
        /// Remote process command.
        /// </summary>
        /// <param name="methodName">Method name</param>
        /// <param name="rpcMode">Rpc type ToAll and ToOwner</param>
        public void RPC(string methodName, NetRPCMode rpcMode, params object[] Params)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter br = new BinaryWriter(ms))
                {
                    br.Write(Id);//ObjectId
                    br.Write(NameToHash(methodName));
                    br.Write((byte)rpcMode);//RPCMode

                    //Params
                    int count = Params == null ? 0 : Params.Length;
                    br.Write((byte)count);
                    if (count > 0)
                    {
                        foreach (object p in Params)
                            br.Write(p);
                    }
                }
                GameNetworkHandler.Instance.SendPakcet(15/*RPC*/, ms.ToArray());
            }
        }
        #endregion


        public void Allocate()
        {
            if (AutoOwner)
            {
                Debug.LogError("Cant allocate auto owner net object !");
                return;
            }
        }
        internal override void BAwake()
        {
            base.BAwake();
            //var _fieldInfos = new List<NetObject_ParamHandler>();
            //foreach (var monoClass in GetComponentsInChildren<MonoBehaviour>().ToList())
            //{
            //    if (monoClass != null)
            //    {
            //        string addressPath = NetworkObjectUtil.GetPath(monoClass.transform, transform);

            //        var selfItems = monoClass.GetComponents<MonoBehaviour>().ToList();
            //        var _type = monoClass.GetType();

            //        foreach (var field in _type
            //            .GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Default | BindingFlags.NonPublic).ToList())
            //        {
            //            var f = field.GetCustomAttribute<AutoBindNetObject>();
            //            if (f != null)
            //                field.SetValue(monoClass, this);

            //            var netParamAttrib = field.GetCustomAttribute<NetParam>(true);
            //            if (netParamAttrib != null)
            //            {
            //                string fieldAddress = $"Path:{addressPath} Order:{selfItems.IndexOf(monoClass)} Type:{_type.Name} Field:{field.Name}";

            //                NetObject_ParamHandler netObject_FieldClass = new NetObject_ParamHandler()
            //                {
            //                    fieldInfo = field,
            //                    fieldValue = field.GetValue(monoClass),
            //                    monoBehaviour = monoClass,
            //                    address = fieldAddress,
            //                    FieldHash = fieldAddress.GetHashCode(),
            //                    Type = field.FieldType.Name,
            //                    SmoothnessParamType = netParamAttrib.Smoothness,
            //                    NetworkObject = this,
            //                };
            //                netObject_FieldClass.smoothedData = netObject_FieldClass.fieldValue;

            //                netObject_FieldClass.lastDataValue = netObject_FieldClass.fieldValue;
            //                netObject_FieldClass.lastDataValue_time = GameNetworkHandler.LocalTime;
            //                netObject_FieldClass.UpdateTime = ServerTime;

            //                if (netParamAttrib.OnChangeCallbackMethodName != null)
            //                    netObject_FieldClass.callBackMethod = _type.GetMethod(netParamAttrib.OnChangeCallbackMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Default | BindingFlags.NonPublic);

            //                _fieldInfos.Add(netObject_FieldClass);
            //                hash_netObjectParams.Add(netObject_FieldClass.FieldHash, netObject_FieldClass);
            //            }
            //        }

            //        foreach (var method in _type
            //        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Default | BindingFlags.NonPublic).ToList())
            //        {
            //            var f = method.GetCustomAttribute<NetRPC>();
            //            if (f != null)
            //            {
            //                int hashCode = Util.CalculateHash(method.Name);

            //                NetObject_MethodClass2 methodClass;
            //                if (!hash_netObjectMethods.TryGetValue(hashCode, out methodClass))
            //                {
            //                    methodClass = new NetObject_MethodClass2();
            //                    methodClass.monoBehaviour = monoClass;
            //                    hash_netObjectMethods.Add(hashCode, methodClass);
            //                }
            //                methodClass.fieldInfos.Add(method);
            //            }
            //        }
            //    }
            //}
            //networkParams = _fieldInfos.ToArray();
            //fieldInfosCount = networkParams.Length;
        }

        [NetViewUpdate(1)]
        void CCBUpdate()
        {
            //foreach (var p in networkParams)
            //{
            //    float lTime = LocalTimeView - 0.02f;
            //    if (p.SmoothnessParamType != ModificationType.Raw)
            //    {
            //        if (p.Type == "Single")
            //        {
            //            p.smoothedData = p.float3DataCurve.Evalulate(lTime);

            //            if (p.NetworkObject.IsMirror || !p.NetworkObject.IsOwner)
            //            {
            //                p.fieldInfo.SetValue(p.monoBehaviour, p.smoothedData);
            //                p.callBackMethod?.Invoke(p.monoBehaviour, null);
            //            }
            //        }
            //        else
            //        if (p.Type == "Vector3")
            //        {
            //            // p.smoothedData = Vector3.Lerp((Vector3)p.smoothedData, (Vector3)p.lastDataValue, GameNetworkHandler.DeltaTime * 10);
            //            p.smoothedData = p.Vector3DataCurve.Evalulate(lTime);

            //            if (p.SmoothnessParamType == ModificationType.Angle)
            //            {
            //                Vector3 deltaPos = p.Vector3DataCurve.Evalulate(lTime) - p.Vector3DataCurve.Evalulate(lTime - 0.3f);

            //                Vector3 velocity = deltaPos / 0.3f;

            //                p.smoothedData = (Vector3)p.smoothedData + (velocity * (PingSec + ParamSyncSendRateSec));
            //            }

            //            if (p.NetworkObject.IsMirror || !p.NetworkObject.IsOwner)
            //            {
            //                p.fieldInfo.SetValue(p.monoBehaviour, p.smoothedData);
            //                p.callBackMethod?.Invoke(p.monoBehaviour, null);
            //            }
            //        }
            //        else
            //        if (p.Type == "Quaternion")
            //        {
            //            //p.smoothedData = Quaternion.Slerp((Quaternion)p.smoothedData, result, Time.deltaTime * 40);
            //            p.smoothedData = p.quaternion3DataCurve.Evalulate(lTime);

            //            if (p.NetworkObject.IsMirror || !p.NetworkObject.IsOwner)
            //            {
            //                p.fieldInfo.SetValue(p.monoBehaviour, p.smoothedData);
            //                p.callBackMethod?.Invoke(p.monoBehaviour, null);
            //            }
            //        }
            //    }
            //}
        }
        internal byte[] GetChangeNetParamsData()
        {
            var changes = networkParams.Where(i => i.NeedToSend).ToList();

            if (changes.Count == 0)
                return null;

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(Id);
                    bw.Write((ushort)changes.Count);
                    foreach (var change in changes)
                    {
                        bw.Write(change.FieldHash);
                        bw.Write(change.Value);
                    }
                }
                return ms.ToArray();
            }
        }

        internal void SetNetParamData(byte[] data, double ServerTime)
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

                        float localTime = (float)(updateTime - GameNetworkHandler.MyEnterTime);
                        if (hash_netObjectParams.TryGetValue(fieldHashAddress, out NetObject_Param field))
                        {
                            object value = br.ReadObject();
                            field.Value = value;
                            field.LocalSetTime = localTime;
                        }
                    }
                }
            }
        }

        #region Util
        private static bool IsEqual(object v1, object v2)
        {
            return
                v1 == null && v2 == null ||
               (v1 is bool) && ((bool)v1 == (bool)v2) ||
               (v1 is int) && ((int)v1 == (int)v2) ||
               (v1 is uint) && ((uint)v1 == (uint)v2) ||
               (v1 is string) && ((string)v1 == (string)v2) ||
               (v1 is Vector3) && ((Vector3)v1 == (Vector3)v2) ||
               (v1 is Quaternion) && ((Quaternion)v1 == (Quaternion)v2) ||
               (v1 is Vector2) && ((Vector2)v1 == (Vector2)v2) ||
               (v1 is double) && ((double)v1 == (double)v2) ||
               (v1 is long) && ((long)v1 == (long)v2) ||
               (v1 is byte) && ((byte)v1 == (byte)v2)

            ;

            //switch (type)
            //{
            //    case "Single":
            //        return (float)v1 == (float)v2;
            //    case "Int32":
            //        return (int)v1 == (int)v2;
            //    case "UInt32":
            //        return (uint)v1 == (uint)v2;
            //    case "Boolean":
            //        return (bool)v1 == (bool)v2;
            //    case "String":
            //        return (string)v1 == (string)v2;
            //    case "Vector3":
            //        return (Vector3)v1 == (Vector3)v2;
            //    case "Vector2":
            //        return (Vector2)v1 == (Vector2)v2;
            //    case "Quaternion":
            //        return (Quaternion)v1 == (Quaternion)v2;
            //    case "Double":
            //        return (double)v1 == (double)v2;
            //    case "Int64":
            //        return (long)v1 == (long)v2;
            //    case "UInt64":
            //        return (ulong)v1 == (ulong)v2;
            //    case "Int16":
            //        return (short)v1 == (short)v2;
            //    case "Byte":
            //        return (byte)v1 == (byte)v2;
            //    case "FlexData":
            //        return (v1 == null && v2 == null) || (v2_prevChangeId == ((FlexData)v2).ChangeId);
            //    default:
            //        return true;
            //}
        }
        #endregion

        internal override void BEnable()
        {
            base.BEnable();
            if (IsOwner)
                active = gameObject.activeSelf;
        }
        internal override void BDisable()
        {
            base.BDisable();
            if (IsOwner)
                active = gameObject.activeSelf;
        }

        [OnChangedParam("active")]
        private void OnChange_active()
        {
            if (active != gameObject.activeSelf)
                gameObject.SetActive(active);
        }
    }

}

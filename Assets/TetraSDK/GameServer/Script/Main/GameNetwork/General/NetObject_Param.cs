using System.Reflection;
using Tetra.Data;
using UnityEngine;
using Tetra.GameNetwork.General;
using System;
using System.Collections.Generic;
using Tetra.Moudule.Evaluable;

namespace Tetra.GameNetwork.General.Core
{
    [Serializable]
    public class NetObject_Param
    {
        public NetworkObject NetworkObject { get; set; }
        public bool isDefault = true;
        public int FieldHash { get; set; }
        public event Action OnChange;
        public object Value { get; set; }
        public float LocalSetTime { get; set; }
        public bool NeedToSend { get; set; }
        public ModificationType mType;

        public void SetValue(object data)
        {
            Value = data;
            NeedToSend = true;
            isDefault = false;
        }
        public void OnChangeParam()
        {
            OnChange?.Invoke();
        }
    }

    internal class NetObject_MethodClass
    {
        public MonoBehaviour monoBehaviour;
        public MethodInfo fieldInfo;
        public int Order;
    }
    internal class NetObject_MethodClass2
    {
        public MonoBehaviour monoBehaviour;
        public List<MethodInfo> fieldInfos = new List<MethodInfo>();
    }
}
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Tetra.Core;
using System.Linq;
using Tetra.Data;
using Newtonsoft.Json.Linq;

namespace Tetra
{
    public class NetworkGameSessionObject : MonoBehaviour
    {
        private class InternalMethodCall
        {
            public SessionMember caller;
            public byte[] payload;
        }
        private bool existInternalCalls = false;
        private readonly List<InternalMethodCall> internalCalls = new List<InternalMethodCall>();

        public GameSessionBase.GS_OBJECT_INFO ObjectInfo { get; private set; }

        public virtual void Awake()
        {
            ObjectInfo = new GameSessionBase.GS_OBJECT_INFO();
            ObjectInfo.TargetObject = this;

            if (classMap.Add(GetType().FullName))
            {
                foreach (var c in GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    int code = Util.CalculateHash(c.Name);
                    if (!methodsMap.ContainsKey(code))
                    {
                        methodsMap.Add(code, c.Name);
                        methodsMapRev.Add(c.Name, code);
                    }
                }
            }

            GameSessionBase.RegisterSessionObject(ObjectInfo);
            NetAwake();
        }
        public virtual void NetAwake()
        {

        }
        public virtual void NetStart()
        {
            IEUpdate();
        }

        public virtual void NetUpdate()
        {
            if (existInternalCalls)
            {
                existInternalCalls = false;

                List<InternalMethodCall> clone = internalCalls.ToList();
                internalCalls.Clear();

                foreach (InternalMethodCall internalCall in clone)
                    OnRecievedPacket(internalCall.caller, internalCall.payload, false);
            }

            IEUpdate();
        }
        public virtual void OnNetDestroy()
        {

        }

        #region CORE
        private static readonly HashSet<string> classMap = new HashSet<string>();
        private static readonly Dictionary<int, string> methodsMap = new Dictionary<int, string>();
        private static readonly Dictionary<string, int> methodsMapRev = new Dictionary<string, int>();

        private readonly Dictionary<string, MethodInfo> name2Methods = new Dictionary<string, MethodInfo>();


        #region RandomGenerator

        public void SetRandomState(int state)
        {
            randomState = state;
        }

        private int randomState;

        public bool RandomBoolean()
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.Range(0f, 1f) > 0.5f;
        }

        public float RandomRange(float min, float max)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.Range(min, max);
        }

        public int RandomRange(int min, int max)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.Range(min, max);
        }

        public Vector3 RandomSphere()
        {
            return UnityEngine.Random.insideUnitSphere;
        }

        public Vector3 RandomSphere(float radius)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.insideUnitSphere * radius;
        }

        public Vector3 RandomSphere(float radiusMin, float radiusMax)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.insideUnitSphere * RandomRange(radiusMin, radiusMax);
        }

        public Vector2 RandomCircle()
        {
            return RandomCircle(1);
        }

        public Vector2 RandomCircle(float radius)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.insideUnitCircle * radius;
        }

        public Vector2 RandomCircle(float radiusMin, float radiusMax)
        {
            randomState++;
            UnityEngine.Random.InitState(randomState);
            return UnityEngine.Random.insideUnitCircle * RandomRange(radiusMin, radiusMax);
        }



        #endregion

        public void NetDestroy()
        {
            if (!ObjectInfo.IsDestroy)
                GameSessionBase.DestroySessionObject(ObjectInfo);
        }

        #region NetCall

        public void NetCall(string methodName)
        {
            NetCall(methodName, new object[0]);
        }

        public void NetCall(string MethodName, params object[] param)
        {
            if (GameSessionBase.Instance.IsLoading)
                return;

            if (methodsMapRev.TryGetValue(MethodName, out int methodCode))
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter br = new BinaryWriter(ms))
                    {
                        br.Write((byte)1);//Type Call method
                                          //br.Write(MethodName);//
                        br.Write(methodCode);
                        foreach (object p in param)
                        {
                            if (p is int)
                            {
                                br.Write((byte)1);//int
                                br.Write((int)p);
                            }
                            else if (p is float)
                            {
                                br.Write((byte)2);//float
                                br.Write((float)p);
                            }
                            else if (p is bool boolean)
                            {
                                br.Write((byte)3);//bool
                                br.Write(boolean);
                            }
                            else if (p is string)
                            {
                                br.Write((byte)4);//string
                                byte[] v = Encoding.UTF8.GetBytes((string)p);
                                br.Write(v.Length);
                                br.Write(v);
                            }
                            else if (p is Vector3)
                            {
                                br.Write((byte)5);//Vector3
                                Vector3 vector3 = (Vector3)p;
                                br.Write(vector3.x);
                                br.Write(vector3.y);
                                br.Write(vector3.z);
                            }
                            else if (p is Vector2)
                            {
                                br.Write((byte)6);//Vector2
                                Vector2 vector2 = (Vector2)p;
                                br.Write(vector2.x);
                                br.Write(vector2.y);
                            }
                            else if (p is long)
                            {
                                br.Write((byte)7);//long
                                br.Write((long)p);
                            }
                            else if (p is byte)
                            {
                                br.Write((byte)8);//byte
                                br.Write((byte)p);
                            }
                            else if (p is FlexData)
                            {
                                br.Write((byte)9);//FlexData
                                byte[] v = Encoding.UTF8.GetBytes(((FlexData)p).ToJObject().ToString());
                                br.Write(v.Length);
                                br.Write(v);
                            }
                            else if (p is JObject)
                            {
                                br.Write((byte)10);//JOject
                                byte[] v = Encoding.UTF8.GetBytes(((JObject)p).ToString());
                                br.Write(v.Length);
                                br.Write(v);
                            }
                            else if (p is JArray)
                            {
                                br.Write((byte)11);//JArray
                                byte[] v = Encoding.UTF8.GetBytes(((JArray)p).ToString());
                                br.Write(v.Length);
                                br.Write(v);
                            }
                        }
                        br.Write((byte)0);//End param
                    }

                    byte[] bytes = ms.ToArray();

                    if (GameSessionBase.Instance.IsSandboxMode)
                    {
                        internalCalls.Add(new InternalMethodCall() { caller = GameSessionBase.Instance.OwnerPlayer, payload = bytes });
                        existInternalCalls = true;
                    }
                    GameSessionBase.Instance.SendSessionObjectPayload(ObjectInfo.ObjectId, bytes);

                }
            }
            else
            {
                Debug.LogError("NetCall : Not found '" + MethodName + "'");
            }

        }

        #endregion

        public static NetworkGameSessionObject NetInstance(NetworkGameSessionObject Source, Vector3 Position, Quaternion Rotation)
        {
            if (Source == null)
                throw new ArgumentException("Source is null");

            NetworkGameSessionObject var = Instantiate(Source.gameObject, Position, Rotation).GetComponent<NetworkGameSessionObject>();

            return var;
        }

        #region NetIEnumerator

        private List<_IE_Manager> _IEnumeratorInProcess = new List<_IE_Manager>();
        private List<_IE_Manager> _new_IEnumeratorInProcess = new List<_IE_Manager>();
        private bool isExistNewIenumerator;
        public void IECall(IEnumerator ie)
        {
            _IE_Manager iem = new _IE_Manager() { currentIe = ie };
            _new_IEnumeratorInProcess.Add(iem);

            isExistNewIenumerator = true;
            iem.Update();
        }
        public IEnumerator IEWait(float time)
        {
            float t = time;
            while (t > 0)
            {
                yield return true;
                t -= GameSessionBase.Instance.DeltaTime;
            }
        }
        public IEnumerator IEWaitUnScaled(float time)
        {
            float t = time;
            while (t > 0)
            {
                yield return true;
                t -= GameSessionBase.Instance.UnScaledDeltaTime;
            }
        }

        private void IEUpdate()
        {
            if (isExistNewIenumerator)
            {
                _IEnumeratorInProcess.AddRange(_new_IEnumeratorInProcess);
                _new_IEnumeratorInProcess.Clear();

                isExistNewIenumerator = false;
            }

            _IEnumeratorInProcess.RemoveAll(i => i.end == true);

            foreach (_IE_Manager ieM in _IEnumeratorInProcess)
            {
                ieM.Update();
            }
        }
        //[System.Serializable()]
        public class _IE_Manager
        {


            //private string info;
            public bool end;

            private bool self = true;
            private _IE_Manager parent;
            private _IE_Manager child;

            public IEnumerator currentIe;

            public void Update()
            {
                if (end)
                    return;

                try
                {
                    if (self)
                    {
                        //info = "GetValue" + GameSessionBase.instance.time;
                        if (currentIe.MoveNext())
                        {
                            if (currentIe.Current is IEnumerator)
                            {
                                child = new _IE_Manager() { currentIe = (IEnumerator)currentIe.Current, parent = this };
                                self = false;
                                child.Update();
                            }
                            else
                            {
                                //Wait 1 Deteminestic frame
                                //info = "GetValue:" + ie.Current.ToString() + " :" +GameSessionBase.instance.time;
                            }
                        }
                        else
                        {
                            end = true;
                            if (parent != null)
                            {
                                parent.child = null;
                                parent.self = true;

                                parent.Update();
                            }
                        }
                    }
                    else
                    {
                        child.Update();
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                    end = true;
                }
            }
        }

        #endregion

        public void OnRecievedPacket(SessionMember caller, byte[] payload, bool fromNet)
        {
            using (MemoryStream ms = new MemoryStream(payload))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    switch (br.ReadByte())
                    {
                        case 1://Call method
                            {
                                List<object> _params = new List<object>();

                                int methodCode = br.ReadInt32();
                                string methodName;//= br.ReadString();

                                if (methodsMap.TryGetValue(methodCode, out methodName))
                                {
                                    while (true)
                                    {
                                        byte paramType = br.ReadByte();

                                        if (paramType == 0)
                                            break;
                                        switch (paramType)
                                        {
                                            case 1://int
                                                _params.Add(br.ReadInt32());
                                                break;
                                            case 2://float
                                                _params.Add(br.ReadSingle());
                                                break;
                                            case 3://bool
                                                _params.Add(br.ReadBoolean());
                                                break;
                                            case 4://string
                                                _params.Add(Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32())));
                                                break;
                                            case 5://vector3
                                                _params.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                                                break;
                                            case 6://vector2
                                                _params.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));
                                                break;
                                            case 7://long
                                                _params.Add(br.ReadInt64());
                                                break;
                                            case 8://byte
                                                _params.Add(br.ReadByte());
                                                break;
                                            case 9://FlexData
                                                _params.Add(
                                                    FlexData.Parse(
                                                        JObject.Parse(Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32())))));
                                                break;
                                            case 10://JObject
                                                _params.Add(JObject.Parse(Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32()))));
                                                break;
                                            case 11://JArray
                                                _params.Add(JArray.Parse(Encoding.UTF8.GetString(br.ReadBytes(br.ReadInt32()))));
                                                break;
                                        }
                                    }

                                }
                                else
                                {
                                    return;
                                }

                                #region CALL
                                if (fromNet || GameSessionBase.Instance.IsSandboxMode)
                                {
                                    MethodInfo method = null;

                                    if (name2Methods.ContainsKey(methodName))
                                    {
                                        name2Methods.TryGetValue(methodName, out method);
                                    }
                                    else
                                    {
                                        method = GetType().GetMethod(methodName);
                                        name2Methods.Add(methodName, method);
                                    }

                                    if (method != null)
                                    {
                                        try
                                        {
                                            if (_params.Count > 0)
                                                method.Invoke(this, _params.ToArray());
                                            else
                                                method.Invoke(this, null);
                                        }
                                        catch (Exception e)
                                        {
                                            Debug.LogError(e);
                                        }
                                    }
                                }
                                #endregion

                            }
                            break;
                    }
                }
            }
        }

        #endregion
    }
}


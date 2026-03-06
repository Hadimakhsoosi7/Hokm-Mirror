using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;

namespace Tetra
{
    [Serializable()]
    public class Account
    {
        public string AccountId { get; set; }
        public string Nickname { get; set; }
        public Avatar avatar { get; set; }

    }
    [Serializable()]
    public class Avatar
    {
        public string id { get; set; }
    }

    [Serializable()]
    public class RequestClass
    {
        public UnityEngine.Object Target { get; set; }
        public Action<ResponseClass> action { get; set; }
        public DateTime datetime { get; set; }
    }
    [Serializable()]
    public class ResponseClass
    {
        public TimeSpan delay { get; set; }
        public JObject result { get; set; }
    }

    //[System.Serializable()]
    //public class DictionaryItem
    //{
    //    public string Fa { get; set; }
    //    public string En { get; set; }
    //    public string Ar { get; set; }
    //    public string Ru { get; set; }
    //    public string Translate
    //    {
    //        get
    //        {
    //            switch (TetraServer.language)
    //            {
    //                case TetraServer.Language.Farsi:
    //                    return Fa;
    //                case TetraServer.Language.English:
    //                    return En;
    //                case TetraServer.Language.Arabic:
    //                    return Ar;
    //                case TetraServer.Language.Russian:
    //                    return Ru;
    //            }

    //            return En;
    //        }
    //    }
    //    public static DictionaryItem Parse(string data)
    //    {
    //        DictionaryItem dictionaryItem = new DictionaryItem();

    //        JObject jObject = JObject.Parse(data);

    //        dictionaryItem.Fa = (string)jObject["Fa"];
    //        dictionaryItem.En = (string)jObject["En"];
    //        dictionaryItem.Ar = (string)jObject["Ar"];
    //        dictionaryItem.Ru = (string)jObject["Ru"];

    //        return dictionaryItem;

    //    }
    //}
    [Serializable()]
    public class MatchResponseClass
    {

    }

    [Serializable()]
    public class Entity : PropertyAttribute
    {
        public string name;
        public string group;

        public Property[] properties;
        public delegate void ONCHANGE(Entity e);
        public event ONCHANGE OnUpdate;
        public event ONCHANGE OnRemove;
        public Property this[string propertyName]
        {
            get
            {
                Property p = properties.ToList().Where(i => i.name == propertyName).FirstOrDefault();

                if (p == null)
                    return new Property() { name = propertyName, notExist = true };
                else
                {
                    p.notExist = false;
                    return p;
                }
            }
        }
        public bool HasProperty(string Name)
        {
            return properties.ToList().Exists(i => i.name == Name);
        }
        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
        public override bool Equals(object obj)
        {
            if (obj is Entity)
            {
                Entity e = (Entity)obj;
                return e.name.Equals(name) && e.group.Equals(group);
            }
            else
                return false;
        }


        public void Update(Action OnUpdated, UnityEngine.Object Target = null)
        {
            JObject input = new JObject();
            input["Name"] = name;
            input["Group"] = group;

            TetraServer.Request("Entity.Update", input, (x) =>
            {
                if ((bool)x.result["Success"])
                {
                    var e = Parse(JObject.Parse((string)x.result["Data"]));
                    properties = e.properties;
                }

                if (OnUpdated != null)
                    OnUpdated();

            }, Target);

        }



        public void _SetOnUpdate()
        {
            if (OnUpdate != null)
                OnUpdate(this);
        }
        public void _SetOnRemove()
        {
            if (OnRemove != null)
                OnRemove(this);
        }

        #region RPC
        private static Dictionary<string, Action<RPCCallBack>> rpcCallbackDic = new Dictionary<string, Action<RPCCallBack>>();
        public static void RPCCallBack(string requestId, RPCCallBack rPCCallBack)
        {
            if (rpcCallbackDic.TryGetValue(requestId, out Action<RPCCallBack> result))
            {
                rpcCallbackDic.Remove(requestId);
                try
                {
                    result(rPCCallBack);
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                }
            }
        }

        public void RPC(string methodName)
        {
            RPC(methodName, null, new object[0]);
        }
        public void RPC(string methodName, Action<RPCCallBack> callback)
        {
            RPC(methodName, callback, new object[0]);
        }
        public void RPC(string methodName, params object[] objects)
        {
            RPC(methodName, null, objects);
        }
        public void RPC(string methodName, Action<RPCCallBack> callback, params object[] objects)
        {
            string requestId = Util.CalculateMD5Hash(Guid.NewGuid().ToString()).Substring(0, 8);

            if (callback != null)
                rpcCallbackDic.Add(requestId, callback);

            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter br = new BinaryWriter(ms))
                {
                    br.Write((byte)1);//EntityRPC
                    br.Write(group);//EntityGroupName
                    br.Write(name);//EntityName

                    br.Write(requestId);//RequestId
                    br.Write(methodName);//MethodName

                    foreach (object p in objects)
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
                TetraServer.Send(bytes, false, true);
            }
        }

        #endregion

        public static Entity Parse(JObject jObject)
        {
            Entity entity = new Entity();
            entity.name = (string)jObject["name"];
            entity.group = (string)jObject["group"];

            List<Property> list = new List<Property>();

            foreach (JObject j in (JArray)jObject["properties"])
                list.Add(Property.Parse(j));
            entity.properties = list.ToArray();

            return entity;
        }

        public JObject ToJObject()
        {
            JObject jO = new JObject();

            jO["name"] = name;
            jO["group"] = group;

            JArray propertiesJArray = new JArray();

            foreach (var p in properties)
                propertiesJArray.Add(p.ToJObject());

            jO["properties"] = propertiesJArray;


            return jO;
        }
    }

    public class RPCCallBack
    {
        public string Error { get; set; }
        public bool Success { get; set; }
        public string Value { get; set; }
    }

    [Serializable()]
    public class Property : PropertyAttribute
    {
        public bool notExist;
        public string name;
        public Type type;
        public SString data = new SString();

        [HideInInspector()]
        private DataCurve _curve;
        [HideInInspector()]
        private Entity _entity;


        private LString _lString;

        //private DictionaryItem _dictionaryItem;
        public float AsFloat
        {
            get
            {
                return float.Parse(data.Value, TetraServer.formatCultureInfo);
            }
        }
        public int AsInt
        {
            get
            {
                return int.Parse(data.Value, TetraServer.formatCultureInfo);
            }
        }
        public bool AsBool
        {
            get
            {
                return bool.Parse(data.Value);
            }
        }
        public bool AsBoolDef(bool Alter)
        {
            if (notExist)
                return Alter;
            else
                return AsBool;
        }
        public string AsString
        {
            get
            {
                return data.Value;
            }
        }
        public DataCurve AsCurve
        {
            get
            {
                if (_curve == null)
                {
                    _curve = new DataCurve();

                    string time = "";
                    string value = "";
                    int c = 0;
                    foreach (string s in data.Value.Split(','))
                    {
                        if (s != "")
                        {
                        L1:
                            switch (c)
                            {
                                case 0:
                                    time = float.Parse(s, TetraServer.formatCultureInfo).ToString(TetraServer.formatCultureInfo);
                                    c = 1;
                                    break;
                                case 1:
                                    value = float.Parse(s, TetraServer.formatCultureInfo).ToString(TetraServer.formatCultureInfo);
                                    c = 2;
                                    goto L1;
                                case 2:
                                    _curve.AddValue(float.Parse(time, TetraServer.formatCultureInfo), float.Parse(value, TetraServer.formatCultureInfo));
                                    c = 0;
                                    break;
                            }
                        }
                    }
                }


                return _curve;
            }
        }
        public List<Entity> AsArrayEntity
        {
            get
            {
                List<Entity> list = new List<Entity>();

                foreach (string item in data.Value.Split(','))
                {
                    string[] a = item.Split('>');

                    Entity e = TetraServer.EntityManager.GetEntity(a[1], a[0]);
                    if (e != null)
                        list.Add(e);

                }

                return list;
            }
        }
        private int is_sub_entity;
        public Entity AsEntity
        {
            get
            {
                if (_entity == null)
                {

                    if (data == null || string.IsNullOrEmpty(data.Value))
                        return null;

                    string[] a = data.Value.Split('>');

                    if (a.Length == 2)
                    {
                        _entity = TetraServer.EntityManager.GetEntity(a[1], a[0]);
                    }
                    else
                    {
                        _entity = null;
                    }

                    if (_entity == null && is_sub_entity == 0)
                    {
                        var e = Entity.Parse(JObject.Parse(data.Value));

                        if (e != null)
                        {
                            is_sub_entity = 1;
                            _entity = e;
                        }
                        else
                        {
                            is_sub_entity = -1;
                        }
                    }

                }
                return _entity;
            }
        }
        //public DictionaryItem AsDictionaryItem
        //{
        //    get
        //    {
        //        if (_dictionaryItem == null)
        //        {
        //            _dictionaryItem = DictionaryItem.Parse(data.Value);
        //        }
        //        return _dictionaryItem;
        //    }
        //}


        public LString AsLString
        {
            get
            {
                if (_lString == null)
                {
                    _lString = LString.Parse(data.Value);
                }

                return _lString;
            }
        }

        public static Property Parse(JObject jObject)
        {
            Property property = new Property();

            property.name = (string)jObject["name"];
            property.data.Value = (string)jObject["data"];

            string type = (string)jObject["type"];
            try
            {
                property.type = (Type)Enum.Parse(typeof(Type), type);
            }
            catch
            {
                property.type = Type.None;
            }
            return property;
        }

        public JObject ToJObject()
        {
            JObject jO = new JObject();
            jO["name"] = name;
            jO["type"] = type.ToString();
            jO["data"] = data.Value;

            return jO;
        }
        public enum Type
        {
            None,
            String,
            Float,
            Int,
            Curve,
            Bool,
            AssetBundle,
            Entity,
            ArrayEntity,
            Dictionary,
            ArrayString,
            LString,
        }
    }
}
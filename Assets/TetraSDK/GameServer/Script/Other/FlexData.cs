using Newtonsoft.Json.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.Linq;
using System.Xml.Linq;
using UnityEngine.Networking;
using Tetra.Core;

namespace Tetra.Data
{
    public class FlexData
    {
        private static bool _ignoreDiff_;
        private static bool _IgnoreChangeEvent_;

        //public delegate void CHANGE(string Name, object Value, FlexData flexData);
        //[Obsolete("Use OnChanged event")]
        //public event CHANGE OnChange;
        public event Action<string, object, FlexData> OnChange;

        public string Name { get; private set; }
        public long ChangeId { get; private set; }
        public JTokenType Type { get; set; }

        #region P
        private FlexData Diff;
        private SString _Data = new SString(null);
        private string Data
        {
            get
            {
                return _Data.Value;
            }
            set
            {
                if (_Data.Value == value)
                    return;

                _Data.Value = value;

                if (!_ignoreDiff_)
                {
                    if (Diff != null)
                    {
                        List<string> path = new List<string>();
                        FlexData f = Parent;
                        while (f != null && f.Parent != null)
                        {
                            path.Add(f.Name);
                            f = f.Parent;
                        }
                        path.Reverse();

                        FlexData mainDiff = Diff;
                        foreach (string s in path)
                            mainDiff = mainDiff[s];

                        FlexData find = mainDiff[Name];
                        find.Data = value;
                        find.Type = Type;
                    }
                }

                FlexData f2 = this;
                while (f2 != null)
                {
                    //if (f2.OnChange != null)
                    //    f2.OnChange(Name, value, f2);

                    if (f2.OnChange != null)
                        f2.OnChange(Name, value, f2);

                    f2 = f2.Parent;
                }
            }
        }
        private FlexData Parent { get; set; }
        private Dictionary<string, FlexData> Children = new Dictionary<string, FlexData>();
        #endregion

        public FlexData()
        {
            Type = JTokenType.Object;
            Name = "ROOT";
            OnChange += FlexData_OnChange;
        }

        private void FlexData_OnChange(string Name, object Value, FlexData flexData)
        {
            ChangeId++;
        }

        public FlexData(string Name)
        {
            Type = JTokenType.Object;
            this.Name = Name;
        }
        public FlexData(string Name, JObject jObject)
        {
            InitFlexData(this, Name, jObject);
        }
        public void Combine(FlexData diff, bool AddToDiff = true, bool IgnoreChangeEvent = true)
        {
            Combine(diff.ToJObject(), AddToDiff, IgnoreChangeEvent);
        }
        public void Combine(JObject diff, bool AddToDiff = true, bool HasChangeEvent = true)
        {
            if (!AddToDiff)
                _ignoreDiff_ = true;

            if (!HasChangeEvent)
                _IgnoreChangeEvent_ = true;

            try
            {
                InternalCombine(this, diff);
            }
            catch
            {
                throw;
            }
            finally
            {
                _ignoreDiff_ = false;
                _IgnoreChangeEvent_ = false;
            }
        }
        private void InternalCombine(FlexData flexData, JObject jo)
        {

            foreach (var p in jo.Properties())
            {
                switch (p.Value.Type)
                {
                    case JTokenType.Object:
                        {
                            InternalCombine(flexData[p.Name], (JObject)p.Value);
                        }
                        break;
                    case JTokenType.Integer:
                        {
                            flexData[p.Name].asInt = (int)p.Value;
                        }
                        break;
                    case JTokenType.Boolean:
                        {
                            flexData[p.Name].asBool = (bool)p.Value;
                        }
                        break;
                    default:
                        {
                            flexData[p.Name].asString = (string)p.Value;
                        }
                        break;
                }

                if (!_IgnoreChangeEvent_)
                {
                    if (flexData.OnChange != null)
                        flexData.OnChange(Name, p.Value.ToString(), flexData);
                }
            }

            //if (flexData.OnChange != null)
            //    flexData.OnChange(Name, p.Value.ToString(), flexData);

        }

        private static void InitFlexData(FlexData sFlexData, string Name, JObject jObject)
        {
            sFlexData.Type = JTokenType.Object;
            sFlexData.Name = Name;
            if (jObject != null)
                foreach (var p in jObject.Properties())
                {
                    switch (p.Value.Type)
                    {
                        case JTokenType.Object:
                            {
                                sFlexData.Children.Add(p.Name, new FlexData(p.Name, (JObject)p.Value) { Parent = sFlexData });
                            }
                            break;
                        case JTokenType.Integer:
                            {
                                sFlexData.Children.Add(p.Name, new FlexData(p.Name)
                                {
                                    Parent = sFlexData,
                                    Data = p.Value.ToString(),
                                    Type = JTokenType.Integer
                                });
                            }
                            break;
                        case JTokenType.Boolean:
                            {
                                sFlexData.Children.Add(p.Name, new FlexData(p.Name)
                                {
                                    Parent = sFlexData,
                                    Data = p.Value.ToString(),
                                    Type = JTokenType.Boolean
                                });
                            }
                            break;
                        default:
                            {
                                sFlexData.Children.Add(p.Name, new FlexData(p.Name)
                                {
                                    Parent = sFlexData,
                                    Data = p.Value.ToString(),
                                    Type = JTokenType.String
                                });
                            }
                            break;
                    }
                }
        }

        public JObject ToJObject()
        {
            return _toJObject(new JObject(), this);
        }
        private JObject _toJObject(JObject result, FlexData sFlexData)
        {
            foreach (var j in sFlexData.Children)
            {
                JObject jObject = new JObject();

                result[j.Key] = jObject;
                if (j.Value.Type == JTokenType.Object)
                    result[j.Key] = j.Value._toJObject(jObject, j.Value);
                else
                {
                    switch (j.Value.Type)
                    {
                        case JTokenType.Integer:
                            result[j.Key] = int.Parse(j.Value.Data);
                            break;
                        case JTokenType.Boolean:
                            result[j.Key] = bool.Parse(j.Value.Data);
                            break;
                        default:
                            result[j.Key] = j.Value.Data;
                            break;
                    }
                }
            }
            return result;
        }

        #region STRING
        public string asString
        {
            get
            {
                string d = Data;

                if (d == null)
                    return "";
                else
                    return d;
            }
            set
            {
                Type = JTokenType.String;
                Data = value;
            }

        }
        public string asStringDef(string def)
        {
            try
            {

                string d = Data;
                if (d == null)
                    return def;
                else
                    return d;
            }
            catch
            {
                return def;
            }
        }

        #endregion
        #region BOOL
        public bool asBool
        {
            get
            {
                try
                {
                    string d = Data;
                    if (d == null)
                        return false;
                    else
                        return bool.Parse(d);
                }
                catch
                {
                    return false;
                }
            }
            set
            {
                Type = JTokenType.Boolean;
                Data = value.ToString();
            }
        }
        public bool asBoolDef(bool def)
        {
            try
            {
                string d = Data;
                if (d == null)
                    return def;
                else
                    return bool.Parse(d);

            }
            catch
            {
                return def;
            }
        }
        #endregion
        #region FLOAT
        public float asFloat
        {
            get
            {
                try
                {
                    string d = Data;
                    if (d == null)
                        return 0;
                    else
                        return float.Parse(d, TetraServer.formatCultureInfo);
                }
                catch
                {
                    return 0;
                }
            }
            set
            {
                Type = JTokenType.String;
                Data = value.ToString(TetraServer.formatCultureInfo);
            }
        }
        public float asFloatDef(float def)
        {
            try
            {
                try
                {
                    string d = Data;
                    if (d == null)
                        return def;
                    else
                        return float.Parse(d, TetraServer.formatCultureInfo);
                }
                catch
                {
                    return 0;
                }

            }
            catch
            {
                return def;
            }
        }
        #endregion
        #region INT
        public int asInt
        {
            get
            {
                try
                {
                    string d = Data;
                    if (d == null)
                        return 0;
                    else
                        return int.Parse(d, TetraServer.formatCultureInfo);
                }
                catch
                {
                    return 0;
                }
            }
            set
            {
                Type = JTokenType.Integer;
                Data = value.ToString(TetraServer.formatCultureInfo);
            }
        }
        public int asIntDef(int def)
        {
            try
            {
                string d = Data;
                if (d == null)
                    return def;
                else
                    return int.Parse(d, TetraServer.formatCultureInfo);
            }
            catch
            {
                return def;
            }
        }
        #endregion
        #region DATETIME
        public DateTime asDatetime
        {
            get
            {
                try
                {
                    string d = Data;
                    if (d == null)
                        return DateTime.MinValue;
                    else
                        return DateTime.Parse(d, TetraServer.formatCultureInfo);
                }
                catch
                {
                    return DateTime.MinValue;
                }
            }
            set
            {
                Type = JTokenType.String;
                Data = value.ToString(TetraServer.formatCultureInfo);
            }

        }
        public DateTime asDatetimeDef(DateTime def)
        {
            try
            {
                string d = Data;
                if (d == null)
                    return def;
                else
                    return DateTime.Parse(d, TetraServer.formatCultureInfo);

            }
            catch
            {
                return def;
            }
        }
        #endregion


        #region JOBJECT
        public JObject asJobject
        {
            get
            {
                try
                {
                    return JObject.Parse(Data);
                }
                catch
                {
                    return new JObject();
                }
            }
            set
            {
                Type = JTokenType.String;
                Data = value.ToString();
            }

        }
        #endregion

        public Entity asEntity
        {
            get
            {
                string[] split = asString.Split(',');
                return TetraServer.EntityManager.GetEntity(split[1], split[0]);
            }
            set
            {
                asString = string.Format("{0},{1}", value.group, value.name);
            }
        }

        public bool Exist(string key)
        {
            return Children.ContainsKey(key);
        }
        public void Clear()
        {
            Type = JTokenType.Object;
            Data = null;
            Children.Clear();
        }
        public FlexData this[int index]
        {
            get
            {
                return this[index.ToString()];
            }
            set
            {
                this[index.ToString()] = value;
            }
        }
        public FlexData this[string key]
        {
            get
            {
                FlexData res;
                if (!Children.TryGetValue(key, out res))
                {
                    res = new FlexData(key) { Parent = this };
                    res.Parent = this;
                    res.Diff = Diff;
                    Children.Add(key, res);
                }
                return res;
            }
            set
            {

                FlexData c;
                if (Children.ContainsKey(key))
                {
                    Children[key].Parent = null;
                    c = new FlexData(key, value.ToJObject()) { Parent = this };
                    Children[key] = c;
                }
                else
                {
                    c = new FlexData(key, value.ToJObject()) { Parent = this };
                    Children.Add(key, c);
                }
                c.Diff = Diff;
                c.Type = value.Type;
                c.Data = value.Data;
            }
        }
        public List<string> GetProperties()
        {
            return Children.Keys.ToList();
        }
        #region implicit
        public static implicit operator FlexData(string value)
        {
            FlexData c = new FlexData();
            c.asString = value;
            return c;
        }
        public static implicit operator FlexData(int value)
        {
            FlexData c = new FlexData();
            c.asInt = value;
            return c;
        }
        public static implicit operator FlexData(float value)
        {
            FlexData c = new FlexData();
            c.asFloat = value;
            return c;
        }
        public static implicit operator FlexData(bool value)
        {
            FlexData c = new FlexData();
            c.asBool = value;
            return c;
        }
        public static implicit operator FlexData(DateTime value)
        {
            FlexData c = new FlexData();
            c.asDatetime = value;
            return c;
        }
        #endregion


        public void SetDiff(FlexData sFlexData)
        {
            Diff = sFlexData;
            foreach (var s in Children)
                s.Value.SetDiff(Diff);
        }
        public static FlexData Parse(string data)
        {
            if (string.IsNullOrEmpty(data))
                return new FlexData();

            try
            {
                var jo = JObject.Parse(data);
                return FlexData.Parse(jo);
            }
            catch
            {

            }

            return new FlexData();
        }
        public static FlexData Parse(JObject data)
        {
            return Pars(data, null);
        }

        [Obsolete("Use Parse")]
        public static FlexData Pars(JObject data)
        {
            return Pars(data, null);
        }

        public static FlexData Pars(JObject data, FlexData diff)
        {


            FlexData s = new FlexData("ROOT");

            InitFlexData(s, s.Name, data);
            s.SetDiff(diff);
            return s;
        }
        public override string ToString()
        {
            return ToJObject().ToString();
        }
    }
}
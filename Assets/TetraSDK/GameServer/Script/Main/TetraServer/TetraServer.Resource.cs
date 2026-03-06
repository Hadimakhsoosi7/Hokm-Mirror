using Newtonsoft.Json.Linq;
using System;
using UnityEngine;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public partial class Resource
        {

            public string Name;

            internal SFloat sValue;

            public SFloat sResetFromValue { get; set; }
            public SFloat sResetToValue { get; set; }
            private SFloat sOfflineDelta { get; set; }

            public TimeLife ResetTimeLife { get; set; }
            public DateTime ResetAtDateTime { get; set; }
            public Resource()
            {
                sOfflineDelta = new SFloat(0);
            }
            public Resource(float offlineDelta)
            {
                sOfflineDelta = new SFloat(offlineDelta);
            }

            public delegate void Change(float fromValue, float toValue, Modifier modifier, string Desc);
            public event Change OnChangeValue;
            public float Value
            {
                get
                {
                    return sValue.Value;
                }
            }
            public static Resource GetResource(string Name)
            {
                var res = Instance.resources.Find(i => i.Name.Equals(Name));
                if (res == null)
                {
                    res = new Resource
                    {
                        Name = Name,
                        sValue = new SFloat(0),
                        sResetToValue = new SFloat(0),
                        sResetFromValue = new SFloat(0),
                        sOfflineDelta = new SFloat(0),
                        ResetTimeLife = TimeLife.Permanent,
                    };
                    Instance.resources.Add(res);
                }
                return res;
            }
            public static float Get(string Name, float Alter = 0)
            {
                Resource r = Instance.resources.Find(i => i.Name.Equals(Name));
                if (r != null)
                {
                    return r.sValue.Value;
                }
                else
                {
                    return Alter;
                }
            }
            public void OnChange(float PrevValue, float CurrentValue, Modifier modifier, string Desc)
            {
                try
                {
                    if (OnChangeValue != null)
                        OnChangeValue(PrevValue, CurrentValue, modifier, Desc);
                }
                catch (Exception e)
                {
                    Debug.Log(e);
                }
            }
            public static void Set(string Name, float Value, string Desc = "")
            {
                Resource r = GetResource(Name);
                float prevVal;

                prevVal = r.sValue.Value;
                r.sValue.Value = Value;

                Instance.SaveData_needForSave = true;

                if (!IsOnline)
                    r.sOfflineDelta.Value += (Value - prevVal);

                r.OnChange(prevVal, Value, Modifier.Clinet, Desc);

                JObject packet = new JObject();
                packet["type"] = "Resource.Set";

                packet["Data"] = new JObject();
                packet["Data"]["ResourceName"] = Name;
                packet["Data"]["Value"] = Value;
                packet["Data"]["Desc"] = Desc;

                Instance.gameConnection.Send(packet.ToString(), true, true);
            }

            public static void Inc(string Name, string Desc = "")
            {
                Earn(Name, 1, Desc);
            }

            public static void Dec(string Name, string Desc = "")
            {
                Earn(Name, -1, Desc);
            }

            public static void Earn(string Name, float Value, string Desc = "")
            {
                Resource r = GetResource(Name);

                float prevVal = r.sValue.Value;

                r.sValue.Value += Value;
                Instance.SaveData_needForSave = true;

                if (!IsOnline)
                    r.sOfflineDelta.Value += Value;

                try
                {
                    if (r.OnChangeValue != null)
                        r.OnChangeValue(prevVal, Value, Modifier.Clinet, Desc);
                }
                catch (Exception e)
                {
                    Debug.Log(e);
                }

                JObject packet = new JObject();
                packet["type"] = "Resource.Earn";
                packet["Data"] = new JObject();
                packet["Data"]["ResourceName"] = Name;
                packet["Data"]["Value"] = Value;
                packet["Data"]["Desc"] = Desc;

                Instance.gameConnection.Send(packet.ToString(), true, true);
            }

            public static void Drain(string Name, float Value, string Desc = "")
            {
                Earn(Name, -Value, Desc);
            }
            public JObject ToJObject()
            {
                JObject jO = new JObject();
                jO["Name"] = Name;
                jO["OfflineDelta"] = sOfflineDelta.Value;
                jO["Value"] = Value;

                return jO;
            }
        }
        public enum Modifier
        {
            Clinet,
            Server,
        }

    }
}
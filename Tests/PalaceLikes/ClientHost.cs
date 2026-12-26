using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine
{
    public class Object
    {
        public static implicit operator bool(Object value) => value != null;
        public static void Destroy(object value) { }
    }
    public class GameObject : Object
    {
        public bool activeSelf=true;
        public MonoBehaviour Owner;
        public void SetActive(bool value)
        {
            bool disable=activeSelf&&!value;activeSelf=value;
            if(disable&&Owner!=null)Owner.GetType().GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(Owner,null);
        }
    }
    public class Component : Object {public GameObject gameObject=new GameObject();}
    public class MonoBehaviour : Component {public MonoBehaviour(){gameObject.Owner=this;}}
    public class SerializeField : Attribute { }
    public static class Time {public static float unscaledTime;}
    public static class Mathf {public static int Min(int a,int b)=>Math.Min(a,b);}
    public static class Debug {public static void LogError(object value) { }}
}
namespace UnityEngine.UI
{
    public class Button : Component
    {
        public bool interactable=true;
        public readonly ClickEvent onClick=new ClickEvent();
        public void Click(){if(interactable)onClick.Invoke();}
    }
    public class ClickEvent
    {
        private event Action clicked;
        public void AddListener(Action action){clicked+=action;}
        public void RemoveListener(Action action){clicked-=action;}
        public void Invoke(){clicked?.Invoke();}
    }
}
namespace TMPro {public class TMP_Text:UnityEngine.Component{public string text;}}
public static class GachaText {public static void DetachLocalization(params TMPro.TMP_Text[] labels) { }}
public static class GameLog {public static void LogWarning(object message) { }}
namespace Tetra.Data
{
    public class FlexData
    {
        private readonly Dictionary<string,FlexData> values=new Dictionary<string,FlexData>();
        public FlexData this[string key]{get{if(!values.ContainsKey(key))values[key]=new FlexData();return values[key];}}
        public string asString;
    }
}
namespace Tetra
{
    public class RPCCallBack {public bool Success;public string Value;}
    public class Request
    {
        public string Entity,Method;public object Payload;public Action<RPCCallBack> Callback;
        public void Reply(string json,bool success=true){Callback(new RPCCallBack{Success=success,Value=json});}
    }
    public class Entity
    {
        private readonly string name;
        public Entity(string value){name=value;}
        public void RPC(string method,Action<RPCCallBack> callback,object payload)
        {TetraServer.Requests.Add(new Request{Entity=name,Method=method,Callback=callback,Payload=payload});}
    }
    public class EntityManager
    {
        public bool Disabled;
        public Entity GetEntity(string name,string group)=>Disabled?null:new Entity(name);
    }
    public static class TetraServer
    {
        public static EntityManager EntityManager=new EntityManager();
        public static readonly List<Request> Requests=new List<Request>();
    }
}

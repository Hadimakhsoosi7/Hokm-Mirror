using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEngine;
using UnityEngine.UI;

public static class AnalyticsManager { public static void Track(string name, object data) { } }

namespace UnityEngine
{
    public class Object
    {
        public static implicit operator bool(Object value) => value != null;
        public static void Destroy(object value) { }
        public static T FindFirstObjectByType<T>(FindObjectsInactive inactive) where T:class {return ComingSoonController.Instance as T;}
    }
    public enum FindObjectsInactive { Include }
    public class GameObject : Object
    {
        public bool activeSelf=true;
        public bool activeInHierarchy=>activeSelf;
        public MonoBehaviour Owner;
        public T GetComponent<T>() where T:class {return null;}
        public void SetActive(bool value)
        {
            bool disable=activeSelf&&!value;activeSelf=value;
            if(disable&&Owner!=null)Owner.GetType().GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(Owner,null);
        }
    }
    public class Component : Object
    {
        public GameObject gameObject=new GameObject();
        public readonly List<Component> Components=new List<Component>();
        public T[] GetComponents<T>() where T:class
        {
            var result=new List<T>();if(this is T own)result.Add(own);
            foreach(var component in Components)if(component is T typed)result.Add(typed);
            return result.ToArray();
        }
    }
    public class MonoBehaviour : Component {public MonoBehaviour(){gameObject.Owner=this;}public bool enabled=true;public bool isActiveAndEnabled=>gameObject.activeSelf&&enabled;}
    public class Sprite : Object { }
    public struct Vector2
    {
        public float x,y;
        public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero=>new Vector2(0,0);
    }
    public class RectTransform:Component {public Vector2 anchorMin,anchorMax,offsetMin,offsetMax;}
    public class SerializeField : Attribute { }
    public class HeaderAttribute:Attribute{public HeaderAttribute(string text){}}
    public class TooltipAttribute:Attribute{public TooltipAttribute(string text){}}
    public static class Time {public static float unscaledTime;}
    public static class Mathf {public static int Min(int a,int b)=>Math.Min(a,b);public static int CeilToInt(float value)=>(int)Math.Ceiling(value);}
    public static class Debug {public static void LogError(object value,object context=null) { }}
}
namespace UnityEngine.UI
{
    public class Image:Component {public UnityEngine.Sprite sprite;}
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
        public void RemoveAllListeners(){clicked=null;}
        public void Invoke(){clicked?.Invoke();}
    }
}
namespace TMPro {public class TMP_Text:UnityEngine.MonoBehaviour{public string text;}public class TextMeshProUGUI:TMP_Text{}}
namespace RTLTMPro {public class RTLTextMeshPro:TMPro.TextMeshProUGUI{public string OriginalText=>text;public void UpdateText(){}}}
public static class GachaText {public static void DetachLocalization(params TMPro.TMP_Text[] labels) { }}
public static class ProfileManager {public static string Nickname;}
public class ProfilePalaceLikeAnimation:UnityEngine.MonoBehaviour
{
    public int Plays,Stops;
    public void Play(){Plays++;}
    public void Stop(){Stops++;}
}
public static class GameLog {public static void LogWarning(object message) { }public static void Log(object message) { }}
public static class CurrencyManager
{
    public static int Cash=100,Coin=100,Refreshes;
    public static bool HasEnoughCash(int amount)=>Cash>=amount;
    public static void Refresh(Action callback=null){Refreshes++;callback?.Invoke();}
}
public class FooterMenu {public static FooterMenu Instance;public void OnShopClicked(){}}
public class AutoPanelAnimator:UnityEngine.MonoBehaviour
{
    public static void OpenPopup(UnityEngine.GameObject obj){obj.SetActive(true);}
    public static void ClosePopup(UnityEngine.GameObject obj){obj.SetActive(false);}
    public void ClosePanel(){gameObject.SetActive(false);}
}
public class ComingSoonController:UnityEngine.MonoBehaviour
{
    public static ComingSoonController Instance=new ComingSoonController();
    public int Messages;
    public string Title,Body;
    public void ShowMessage(string title,string body){Messages++;Title=title;Body=body;}
}
namespace Tetra.Data
{
    public class FlexData
    {
        private readonly Dictionary<string,FlexData> values=new Dictionary<string,FlexData>();
        public FlexData this[string key]{get{if(!values.ContainsKey(key))values[key]=new FlexData();return values[key];}}
        public string asString;
        public int asInt;
        public bool asBool;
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
        public static string AccountId;
        public static class Clan
        {
            public static bool Exist;
            public static string ClanId,Name;
            public static List<ClanMember> Members;
            public class ClanMember {public string AccountId;public int Access;}
        }
    }
}

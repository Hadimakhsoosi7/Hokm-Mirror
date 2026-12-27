using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

public class RPCAttribute : Attribute { }
public class RPCResponse { public JObject Last; public void Echo(object value) { Last = (JObject)value; } }
public class FlexData
{
    private readonly Dictionary<string, FlexData> fields = new Dictionary<string, FlexData>();
    private int? number;
    public FlexData this[string name] { get { if (!fields.ContainsKey(name)) fields[name] = new FlexData(); return fields[name]; } }
    public string asString;
    public int asInt { get => number ?? 0; set => number = value; }
    public int asIntDef(int fallback) => number ?? fallback;
    public string asStringDef(string fallback) => asString ?? fallback;
}
public class User
{
    public string Id = Guid.NewGuid().ToString("N");
    public FlexData ClientFlexData = new FlexData(), ServerFlexData = new FlexData();
    public JObject Items = new JObject();
    public bool PalaceAvailable = true, HasPalaceAccess = true;
    public int Arena = 1, Loads;
    public void Analytics(string name, int amount, string type) { }
    public Entity GetEntity(string name, string group) => PalaceAvailable ? new Entity { User = this } : null;
}
public static class UserManager
{
    public static readonly Dictionary<string, User> Users = new Dictionary<string, User>();
    public static void Get(string id, Action<User> callback) { Users.TryGetValue(id, out var u); callback(u); }
}
public partial class GachaProbe
{
    private object Gate(User u) => string.Intern("Hokm.CashHistory.Gate." + ((u.Id.GetHashCode() & 0x7fffffff) % 128));
    private bool HasAccess(User u) => u.HasPalaceAccess;
    private int Arena(User u) => u.Arena;
    private JObject Obj(JObject state, string key) => (JObject)state[key];
    private JObject Load(User u) { u.Loads++; return new JObject { ["Items"] = u.Items.DeepClone() }; }
}
public class Entity
{
    public User User;
    public EntityCode Code = new EntityCode();
    public bool DropNextBuyReply;
    public int VerifyCalls;
    public object Invoke(string method, object[] args) => new GachaProbe().GetThrowableUnlockItems((User)args[0]);
    public void RPC(string method, Action<Tetra.RPCCallBack> callback, FlexData request)
    {
        var response = new RPCResponse();
        if (method == "GetThrowablePrices") Code.GetThrowablePrices(response, User, request);
        else if (method == "ThrowItemRequest") Code.ThrowItemRequest(response, User, request);
        else if (method == "VerifyThrowable") { VerifyCalls++; Code.VerifyThrowable(response, User, request); }
        else throw new Exception("Unexpected RPC " + method);
        if (DropNextBuyReply && method == "ThrowItemRequest")
        { DropNextBuyReply = false; callback(new Tetra.RPCCallBack()); return; }
        callback(new Tetra.RPCCallBack { Success = true, Value = response.Last.ToString() });
    }
}
namespace Tetra.Data { public class NamespaceMarker { } }
namespace Tetra
{
    public class RPCCallBack { public bool Success; public string Value; }
    public class EntityManager { public Entity Entity; public Entity GetEntity(string name, string group) => Entity; }
    public static class TetraServer
    {
        public static EntityManager EntityManager = new EntityManager();
        public static void CheckSyncClientFlexData(Action callback) => callback();
    }
}
namespace UnityEngine
{
    public class Object
    {
        public static Object LastInstantiated;
        public static implicit operator bool(Object value) => value != null;
        public static T Instantiate<T>(T prefab, Transform parent) where T : Object
        {
            if (prefab is GameObject go) return (T)(LastInstantiated = go.Clone());
            return (T)Activator.CreateInstance(prefab.GetType());
        }
        public static void Destroy(Object value) { }
        public static T FindObjectOfType<T>() where T : Object => null;
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject?.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>() where T : Component => gameObject.GetComponent<T>();
        public T GetComponentInParent<T>() where T : Component
        {
            var own = gameObject.GetComponent<T>();
            return own ?? transform.parent?.GetComponentInParent<T>();
        }
        public T[] GetComponents<T>() where T : Component => Array.Empty<T>();
    }
    public class MonoBehaviour : Component
    {
        public bool isActiveAndEnabled = true;
        public bool enabled = true;
        public List<IEnumerator> Coroutines = new List<IEnumerator>();
        public Coroutine StartCoroutine(IEnumerator routine) { if (routine.MoveNext()) Coroutines.Add(routine); return new Coroutine { Routine = routine }; }
        public void StopCoroutine(Coroutine routine) => Coroutines.Remove(routine.Routine);
    }
    public class Coroutine { public IEnumerator Routine; }
    public class GameObject : Object
    {
        public RectTransform transform;
        public bool activeSelf;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
        private readonly Dictionary<Type, Component> components = new Dictionary<Type, Component>();
        public GameObject() : this("") { }
        public GameObject(string name) { transform = new RectTransform { gameObject = this }; }
        public void SetActive(bool value) => activeSelf = value;
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; components[typeof(T)] = c; return c; }
        public T GetComponent<T>() where T : Component
        {
            if (transform is T t) return t;
            components.TryGetValue(typeof(T), out var result); return result as T;
        }
        public T GetComponentInChildren<T>() where T : Component => GetComponent<T>();
        public GameObject Clone()
        {
            var result = new GameObject();
            var animator = GetComponent<Animator>();
            if (animator != null) result.AddComponent<Animator>().runtimeAnimatorController = animator.runtimeAnimatorController;
            return result;
        }
    }
    public class Transform : Component, IEnumerable
    {
        public Transform parent;
        public Vector3 localPosition, localScale = Vector3.one;
        public Vector3 position
        {
            get => parent == null ? localPosition : parent.TransformPoint(localPosition);
            set => localPosition = parent == null ? value : parent.InverseTransformPoint(value);
        }
        public Quaternion localRotation;
        public void SetParent(Transform parent, bool world) { this.parent = parent; }
        public void SetAsLastSibling() { }
        private Vector3 Rotate(Vector3 value, float degrees)
        {
            double angle = degrees * Math.PI / 180;
            return new Vector3((float)(value.x * Math.Cos(angle) - value.y * Math.Sin(angle)),
                (float)(value.x * Math.Sin(angle) + value.y * Math.Cos(angle)), value.z);
        }
        public Vector3 TransformPoint(Vector3 point)
        {
            var local = Rotate(new Vector3(point.x * localScale.x, point.y * localScale.y, point.z * localScale.z), localRotation.zAngle) + localPosition;
            return parent == null ? local : parent.TransformPoint(local);
        }
        public Vector3 InverseTransformPoint(Vector3 point)
        {
            var local = Rotate((parent == null ? point : parent.InverseTransformPoint(point)) - localPosition, -localRotation.zAngle);
            return new Vector3(local.x / localScale.x, local.y / localScale.y, local.z / localScale.z);
        }
        public Vector3 TransformVector(Vector3 vector)
        {
            var local = Rotate(new Vector3(vector.x * localScale.x, vector.y * localScale.y, vector.z * localScale.z), localRotation.zAngle);
            return parent == null ? local : parent.TransformVector(local);
        }
        public IEnumerator GetEnumerator() => Array.Empty<Transform>().GetEnumerator();
    }
    public class RectTransform : Transform
    {
        public enum Axis { Horizontal, Vertical }
        public void SetSizeWithCurrentAnchors(Axis axis, float size)
        {
            if (axis == Axis.Vertical) { sizeDelta.y = size; rect.height = size; }
            else { sizeDelta.x = size; rect.width = size; }
        }
        public Vector2 sizeDelta, anchoredPosition;
        public Rect rect;
        public void GetWorldCorners(Vector3[] corners)
        {
            corners[0] = TransformPoint(new Vector3(rect.xMin, rect.yMin, 0));
            corners[1] = TransformPoint(new Vector3(rect.xMin, rect.yMax, 0));
            corners[2] = TransformPoint(new Vector3(rect.xMax, rect.yMax, 0));
            corners[3] = TransformPoint(new Vector3(rect.xMax, rect.yMin, 0));
        }
    }
    public struct Rect
    {
        public float width, height;
        private float centerX, centerY;
        public Rect(float x, float y, float width, float height)
        {
            this.width = width; this.height = height;
            centerX = x + width / 2; centerY = y + height / 2;
        }
        public float xMin => centerX - width / 2;
        public float xMax => centerX + width / 2;
        public float yMin => centerY - height / 2;
        public float yMax => centerY + height / 2;
        public Vector2 center => new Vector2(centerX, centerY);
        public Vector2 min => new Vector2(xMin, yMin);
        public Vector2 max => new Vector2(xMax, yMax);
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2();
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3();
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float b) => new Vector3(a.x * b, a.y * b, a.z * b);
    }
    public struct Quaternion
    {
        public float zAngle;
        public static Quaternion identity => new Quaternion();
        public static Quaternion Euler(float x, float y, float z) => new Quaternion { zAngle = z };
    }
    public struct Color { public float a; }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public class Camera : Object { }
    public class Canvas : Component
    {
        public Canvas rootCanvas => this;
        public RenderMode renderMode;
        public Camera worldCamera;
        public static void ForceUpdateCanvases() { }
    }
    public static class Screen
    {
        public static int width = 1920, height = 1080;
        public static Rect safeArea = new Rect(0, 0, 1920, 1080);
    }
    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera camera, out Vector2 local)
        {
            local = new Vector2(rect.rect.xMin + screenPoint.x / Screen.width * rect.rect.width,
                rect.rect.yMin + screenPoint.y / Screen.height * rect.rect.height);
            return true;
        }
    }
    public class CanvasGroup : Component { public float alpha; public bool interactable, blocksRaycasts; }
    public class Sprite : Object { }
    public class AudioClip : Object { public float length; }
    public class AudioSource : Component
    {
        public float volume = 1f;
        public bool mute, loop, playOnAwake, isPlaying;
        public AudioClip clip;
        public int Played;
        public void Play() { isPlaying = true; }
        public void PlayOneShot(AudioClip sound, float volume) { Played++; }
    }
    public class AnimationClip : Object { public float length; }
    public class ScriptableObject : Object { }
    public class Animator : Component
    {
        public RuntimeAnimatorController runtimeAnimatorController;
        public void SetTrigger(string name) { }
    }
    public class RuntimeAnimatorController { public AnimationClip[] animationClips = Array.Empty<AnimationClip>(); }
    public class WaitForSeconds { public float Seconds; public WaitForSeconds(float seconds) { Seconds = seconds; } }
    public class WaitForSecondsRealtime { public float Seconds; public WaitForSecondsRealtime(float seconds) { Seconds = seconds; } }
    public static class Mathf
    {
        public const float Rad2Deg = 57.29578f;
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float MoveTowards(float current, float target, float maxDelta) =>
            Math.Abs(target - current) <= maxDelta ? target : current + Math.Sign(target - current) * maxDelta;
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 0.000001f;
    }
    public static class Random { private static readonly System.Random Source = new System.Random(123); public static int Range(int min, int max) => Source.Next(min, max); }
    public static class Time { public static float realtimeSinceStartup; public static float deltaTime = 1f / 60f, unscaledDeltaTime = 1f / 60f; }
    public static class Debug { public static void LogError(string message) { } public static void LogWarning(string message) { } }
    public class SerializeField : Attribute { }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string name) { } }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string name) { } }
    public class MinAttribute : Attribute { public MinAttribute(float min) { } }
    public class TextAreaAttribute : Attribute { public TextAreaAttribute(int min, int max) { } }
    public class CreateAssetMenuAttribute : Attribute { public string fileName, menuName; }
}
namespace UnityEngine.UI
{
    public class ScrollRect : Component
    {
        public RectTransform viewport;
        public float verticalNormalizedPosition;
        public void StopMovement() { }
    }
    public class GridLayoutGroup : Component
    {
        public enum Constraint { FixedColumnCount }
        public Constraint constraint;
        public int constraintCount;
        public Vector2 cellSize, spacing;
    }
    public static class LayoutRebuilder { public static void ForceRebuildLayoutImmediate(RectTransform rect) { } }
    public class Image : Component
    {
        public Sprite sprite;
        private Sprite overriddenSprite;
        public Sprite overrideSprite { get => overriddenSprite ?? sprite; set => overriddenSprite = value; }
        public bool enabled = true;
        public Color color;
        public RectTransform rectTransform => gameObject.transform;
    }
    public class Button : Component
    {
        public bool interactable;
        public ClickEvent onClick = new ClickEvent();
        public class ClickEvent
        {
            private Action listeners;
            public void RemoveAllListeners() => listeners = null;
            public void AddListener(Action action) => listeners += action;
            public void Invoke() => listeners?.Invoke();
        }
    }
}
public static class AutoPanelAnimator
{
    public static void OpenPopup(UnityEngine.GameObject popup) => popup.SetActive(true);
}
namespace TMPro
{
    public enum TextOverflowModes { Page }
    public class TMP_TextInfo { public int pageCount = 1; }
    public class TMP_Text : Component
    {
        public string text;
        public bool raycastTarget;
        public int pageToDisplay;
        public TextOverflowModes overflowMode;
        public TMP_TextInfo textInfo = new TMP_TextInfo();
        public void ForceMeshUpdate(bool ignoreActiveState, bool forceTextReparsing) { }
    }
    public class TextMeshProUGUI : TMP_Text { }
}
namespace RTLTMPro { public class RTLTextMeshPro : TMPro.TextMeshProUGUI { public bool Farsi, ForceFix, PreserveNumbers; public void UpdateText() { } } }
namespace RTLLocalizationStudio { public class LocalizedLabel : MonoBehaviour { public int Refreshes; public void RefreshWrittenText() { Refreshes++; } } }
public static class GachaService
{
    public static JObject Catalog;
    public static JObject CatalogSnapshot => Catalog == null ? null : (JObject)Catalog.DeepClone();
}
public enum LeanTweenType { easeInOutQuad, linear }
public class LTBezierPath { public Vector3[] pts; public LTBezierPath(Vector3[] points) { pts = points; } }
public class Tween
{
    public Action Complete;
    public Tween setEaseOutBack() => this;
    public Tween setEase(LeanTweenType type) => this;
    public Tween setOnComplete(Action callback) { Complete = callback; return this; }
    public Tween setIgnoreTimeScale(bool value) => this;
    public Tween setEaseOutQuad() => this;
    public Tween setEaseInOutSine() => this;
    public Tween setLoopPingPong(int times) => this;
}
public static class LeanTween
{
    public static int Rotations, Moves, Shakes;
    public static float Delay;
    public static Tween Flight;
    public static Tween scale(GameObject go, Vector3 scale, float duration) => new Tween();
    public static Tween move(GameObject go, Vector3[] path, float duration) { Moves++; return Flight = new Tween(); }
    public static Tween rotateZ(GameObject go, float z, float duration) { Rotations++; return new Tween(); }
    public static void cancel(GameObject go) { }
    public static Tween delayedCall(float delay, Action action) { Delay = delay; return new Tween(); }
    public static Tween alphaCanvas(CanvasGroup group, float alpha, float duration) => new Tween();
    public static Tween moveLocalX(GameObject go, float x, float duration) { Shakes++; return new Tween(); }
}
public static class CurrencyManager
{
    public static bool IsInitialized = true;
    public static void Refresh() { }
    public static bool HasEnoughCoin(int cost) => true;
    public static bool HasEnoughCash(int cost) => true;
    public static void ExchangeCashForCoin(int cash, Action onSuccess, Action<string> onError) => onSuccess();
}
public class NotEnoughCurrencyManager
{
    public static NotEnoughCurrencyManager Instance;
    public void HandleCoinShortage(int cost, Action<int> onPayWithCashConfirmed, Action onGoToStoreClicked) { }
    public void HandleCashShortage(int cost, Action onGoToStoreClicked) { }
}
public partial class HokmUIManager : MonoBehaviour
{
    public ThrowableAnimator throwableAnimator;
    public ThrowableDatabase throwableDatabase;
    private int ToSeatIndex(int index) => index;
    public void ShowWarningToast(string message) { }
}
public static class GameLog { public static void Log(string message) { } public static void LogWarning(string message) { } }
public class Member { public string AccountId; }
public static class AnalyticsManager { public static void Track(string name, object data) { } }
public static class PlayerEngagementAnalytics { public static void CountInteraction(string kind, string item, bool blocked) { } }
public partial class HokmGameSession : MonoBehaviour
{
    public bool IsTutorial;
    public string PeekModeName => "Hokm";
    // The real GameSessionBase exposes a float Time member that shadows UnityEngine.Time.
    public float Time { get; set; }
    public string Id = "session";
    public bool hasSessionStarted = true, IsLoading, IsCatchingUp;
    public int MyPlayerIndex;
    private const int PLAYER_COUNT = 4;
    public List<Member> Members = new List<Member> { new Member(), new Member(), new Member(), new Member() };
    public bool Ghost;
    public string LastNetCall;
    public int Received;
    public Action<int, int, string> OnThrowableReceived;
    private bool IsLiarsGhost(int index) => Ghost;
    private void NetCall(string method, params object[] args) => LastNetCall = method;
    private void InvokeGameEventSafely(Action<int, int, string> action, string name, int sender, int target, string item) { Received++; action?.Invoke(sender, target, item); }
    private void InvokeGameEventSafely<T>(Action<T> action, string name, T arg) { action?.Invoke(arg); }
}

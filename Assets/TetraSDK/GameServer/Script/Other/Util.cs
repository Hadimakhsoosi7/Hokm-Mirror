
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Tetra.Core.Cmpression;
using Tetra.Data;
using UnityEditor;
using UnityEngine;
namespace Tetra.Core
{
    public static class Util
    {
        public static void Init()
        {
            _mainThreadProcess = mainThreadProcess;
        }
        private static MainThreadProcess _mainThreadProcess;
        public static MainThreadProcess mainThreadProcess
        {
            get
            {
                if (_mainThreadProcess)
                    return _mainThreadProcess;

                if (Thread.CurrentThread.Name != "TETRA")
                {
                    _mainThreadProcess = GameObject.FindObjectOfType<MainThreadProcess>();
                    if (!_mainThreadProcess)
                    {

                        _mainThreadProcess = new GameObject("TETRA_PROCESS").AddComponent<MainThreadProcess>();
                        _mainThreadProcess.gameObject.hideFlags = HideFlags.HideInHierarchy;
                        GameObject.DontDestroyOnLoad(_mainThreadProcess.gameObject);
                    }
                }

                return _mainThreadProcess;

            }
        }
        public static void Run_mainThread(Action action)
        {
            mainThreadProcess.RegisterTask(action);
        }
        public static Thread Run_newThread(Action action)
        {
            if (Thread.CurrentThread.Name != "TETRA")
            {
                _mainThreadProcess = mainThreadProcess;
            }

            Thread th = new Thread(new ThreadStart(() =>
            {
                try
                {
                    if (action != null)
                        action();
                }
                catch (ThreadAbortException)
                {

                }
                catch (Exception e)
                {
                    LogError(e);
                }
            }
            ));
            th.Name = "TETRA";
            th.Priority = System.Threading.ThreadPriority.Highest;
            th.IsBackground = true;
            th.Start();

            return th;
        }
        public static Coroutine StartCoroutine(IEnumerator enumerator)
        {

            return mainThreadProcess.StartCoroutine(enumerator);
        }
        public static void StopCoroutine(Coroutine coroutine)
        {
            mainThreadProcess.StopCoroutine(coroutine);
        }


        #region Compression
        public static byte[] Decompress(byte[] gzip)
        {
            // Create a GZIP stream with decompression mode.
            // ... Then create a buffer and write into while reading from the GZIP stream.
            using (GZipStream stream = new GZipStream(new MemoryStream(gzip), Cmpression.CompressionMode.Decompress))
            {
                const int size = 4096;
                byte[] buffer = new byte[size];
                using (MemoryStream memory = new MemoryStream())
                {
                    int count = 0;
                    do
                    {
                        count = stream.Read(buffer, 0, size);
                        if (count > 0)
                        {
                            memory.Write(buffer, 0, count);
                        }
                    }
                    while (count > 0);
                    return memory.ToArray();
                }
            }
        }
        public static byte[] Compress(byte[] raw)
        {
            using (MemoryStream memory = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(memory,
                CompressionMode.Compress, true))
                {
                    gzip.Write(raw, 0, raw.Length);
                }
                return memory.ToArray();
            }
        }
        #endregion

        public static string CalculateMD5Hash(string input)
        {
            MD5 md5 = System.Security.Cryptography.MD5.Create();

            byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);

            byte[] hash = md5.ComputeHash(inputBytes);

            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < hash.Length; i++)
                sb.Append(hash[i].ToString("X2"));

            return sb.ToString();

        }
        public static string CalculateMD5Hash(byte[] bytes)
        {
            MD5 md5 = System.Security.Cryptography.MD5.Create();

            byte[] hash = md5.ComputeHash(bytes);

            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < hash.Length; i++)
                sb.Append(hash[i].ToString("X2"));

            return sb.ToString();
        }
        public static string GetDeviceModelUniqueName()
        {
#if UNITY_ANDROID
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    var appInfo = currentActivity.Call<AndroidJavaObject>("getApplicationInfo");
                    var nativeLibDir = appInfo.Get<string>(System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String("bmF0aXZlTGlicmFyeURpcg==")));

                    if (string.IsNullOrEmpty(nativeLibDir) || !Directory.Exists(nativeLibDir))
                    {
                        return null;
                    }

                    var files = Directory.GetFiles(nativeLibDir)
                                         .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                                         .ToArray();

                    if (files.Length == 0)
                    {
                        using (var md5Empty = MD5.Create())
                        {
                            var empty = md5Empty.ComputeHash(new byte[0]);
                            return BytesToHex(empty);
                        }
                    }

                    using (var md5 = MD5.Create())
                    {
                        byte[] buffer = new byte[8192];
                        bool anyTransformed = false;

                        foreach (var filePath in files)
                        {
                            var fileName = Path.GetFileName(filePath);
                            var nameBytes = Encoding.UTF8.GetBytes(fileName);

                            md5.TransformBlock(nameBytes, 0, nameBytes.Length, null, 0);
                            anyTransformed = true;

                            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                            {
                                int read;
                                while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
                                {
                                    md5.TransformBlock(buffer, 0, read, null, 0);
                                }
                            }
                        }

                        if (!anyTransformed)
                        {
                            md5.TransformFinalBlock(new byte[0], 0, 0);
                        }
                        else
                        {
                            md5.TransformFinalBlock(new byte[0], 0, 0);
                        }

                        var finalHash = md5.Hash;
                        return BytesToHex(finalHash);
                    }
                }
            }
            catch
            {
                return "NONE";
            }
            
/* #elif UNITY_IOS
            try
            {
                IntPtr hashPtr = IOSGetDeviceModelUniqueName();
                return  "" + Marshal.PtrToStringAnsi(hashPtr);
            }
            catch (Exception e)
            {
                return "None";
            }*/
#else
            return "NONE";
#endif
            }
        static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
        public static void SetCurveLinear(AnimationCurve curve)
        {
            for (int i = 0; i < curve.keys.Length; ++i)
            {
                float intangent = 0;
                float outtangent = 0;
                bool intangent_set = false;
                bool outtangent_set = false;
                Vector2 point1;
                Vector2 point2;
                Vector2 deltapoint;
                Keyframe key = curve[i];

                if (i == 0)
                {
                    intangent = 0; intangent_set = true;
                }

                if (i == curve.keys.Length - 1)
                {
                    outtangent = 0; outtangent_set = true;
                }

                if (!intangent_set)
                {
                    point1.x = curve.keys[i - 1].time;
                    point1.y = curve.keys[i - 1].value;
                    point2.x = curve.keys[i].time;
                    point2.y = curve.keys[i].value;

                    deltapoint = point2 - point1;

                    intangent = deltapoint.y / deltapoint.x;
                }
                if (!outtangent_set)
                {
                    point1.x = curve.keys[i].time;
                    point1.y = curve.keys[i].value;
                    point2.x = curve.keys[i + 1].time;
                    point2.y = curve.keys[i + 1].value;

                    deltapoint = point2 - point1;

                    outtangent = deltapoint.y / deltapoint.x;
                }

                key.inTangent = intangent;
                key.outTangent = outtangent;
                curve.MoveKey(i, key);
            }
        }

        public static void LogError(Exception e)
        {
            if (e is ThreadAbortException)
            {

            }
            else
            {
                if (Thread.CurrentThread.Name == "TETRA")
                {
                    if (_mainThreadProcess != null)
                        Run_mainThread(() => { Debug.LogError(e); });
                }
                else
                {
                    _mainThreadProcess = mainThreadProcess;

                    Debug.LogError(e);
                }
            }
        }
        public static void Log(string log)
        {
            string _log = log;
            System.Diagnostics.StackTrace t = new System.Diagnostics.StackTrace();

            _log += "\n" + t.ToString();

            Action action = () => { Debug.Log(_log); };

            if (Thread.CurrentThread.Name == "TETRA")
            {
                if (_mainThreadProcess != null)
                    Run_mainThread(action);
            }
            else
            {
                _mainThreadProcess = mainThreadProcess;
                action();
            }
        }

        public static string FormatBytes(Int64 bytes)
        {
            if (bytes >= 0x1000000000000000) { return ((double)(bytes >> 50) / 1024).ToString("0.### EB"); }
            if (bytes >= 0x4000000000000) { return ((double)(bytes >> 40) / 1024).ToString("0.### PB"); }
            if (bytes >= 0x10000000000) { return ((double)(bytes >> 30) / 1024).ToString("0.### TB"); }
            if (bytes >= 0x40000000) { return ((double)(bytes >> 20) / 1024).ToString("0.### GB"); }
            if (bytes >= 0x100000) { return ((double)(bytes >> 10) / 1024).ToString("0.### MB"); }
            if (bytes >= 0x400) { return ((double)(bytes) / 1024).ToString("0.###") + " KB"; }
            return bytes.ToString("0 Bytes");
        }

        public static int CalculateHash(string input)
        {
            MD5 md5 = System.Security.Cryptography.MD5.Create();

            byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);

            byte[] hash = md5.ComputeHash(inputBytes);

            return BitConverter.ToInt32(hash, 0);
        }
        static MD5 md5Long = System.Security.Cryptography.MD5.Create();

        public static long CalculateHashLong(string input)
        {

            byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);

            byte[] hash = md5Long.ComputeHash(inputBytes);

            return BitConverter.ToInt64(hash, 0);
        }


        public static List<T> JsonToListOfOvjects<T>(string jArray)
        {
            List<T> ts = new List<T>();

            foreach (JObject jo in JArray.Parse(jArray))
            {
                ts.Add(JsonUtility.FromJson<T>(jo.ToString()));
            }

            return ts;
        }

        //[DllImport("__Internal")]
        // private static extern IntPtr IOSGetDeviceModelUniqueName();

        public static string GetTetraId()
        {

#if UNITY_EDITOR
            TetraConfig tetraConfig = Resources.Load<TetraConfig>("TetraConfig");
            if (tetraConfig != null)
                return tetraConfig.EditorSign;
            else
                return "";
#else
            try
            {
                AndroidJavaObject activityContext = null;
                using (AndroidJavaClass activityClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    activityContext = activityClass.GetStatic<AndroidJavaObject>("currentActivity");
                }

                using (AndroidJavaClass pluginClass = new AndroidJavaClass("com.tetrapuzzle.unityplugin.Utility"))
                {
                    if (pluginClass != null)
                    {
                        pluginClass.CallStatic("SetActivity", activityContext);
                        return Tetra.Core.Util.CalculateMD5Hash("TETRA" + pluginClass.CallStatic<string>("GetTetraID"));
                    }
                }

                return "None";
            }
            catch (Exception e)
            {
                return "None";
            }
#endif
        }



        public static string AsStringDef(this JObject jObject, string name, string def = null)
        {
            if (jObject == null)
                return def;
            else
            {
                try
                {
                    if (jObject[name] != null)
                        return (string)jObject[name];
                    else
                        return def;
                }
                catch
                {
                    return def;
                }
            }
        }
        public static int AsIntDef(this JObject jObject, string name, int def = 0)
        {
            if (jObject == null)
                return def;
            else
            {
                try
                {
                    if (jObject[name] != null)
                        return (int)jObject[name];
                    else
                        return def;
                }
                catch
                {
                    return def;
                }
            }
        }
        public static double AsDoubleDef(this JObject jObject, string name, double def = 0)
        {
            if (jObject == null)
                return def;
            else
            {
                try
                {
                    if (jObject[name] != null)
                        return (double)jObject[name];
                    else
                        return def;
                }
                catch
                {
                    return def;
                }
            }
        }
        public static bool AsBoolDef(this JObject jObject, string name, bool def = false)
        {
            if (jObject == null)
                return def;
            else
            {
                try
                {
                    if (jObject[name] != null)
                        return (bool)jObject[name];
                    else
                        return def;
                }
                catch
                {
                    return def;
                }
            }
        }


        public static JObject CombineJson(JObject object1, JObject object2)
        {
            object1.Merge(object2, new JsonMergeSettings
            {
                MergeArrayHandling = MergeArrayHandling.Union
            });
            return object1;
        }
    }
#if UNITY_EDITOR
    public static class EditorUtil
    {
        public static string FindResourceAddress(UnityEngine.Object target)
        {
            string addressNew = AssetDatabase.GetAssetPath(target).Replace(@"Assets/Resources/", "");

            int findIndex = addressNew.IndexOf(".prefab");
            if (findIndex != -1)
                addressNew = addressNew.Substring(0, findIndex);

            findIndex = addressNew.IndexOf("Resources/");
            if (findIndex != -1)
            {
                addressNew = addressNew.Substring(findIndex + "Resources/".Length, addressNew.Length - (findIndex + "Resources/".Length));
            }
            else
            {
                return null;
            }

            return addressNew;
        }
    }
#endif

    public sealed class FuncResult<T>
    {
        public T Item { get; private set; }
        public bool Success { get; private set; }

        public string ErrorMessage { get; private set; }

        public static FuncResult<T> Successful(T Data)
        {
            return Make(Data, true, null);
        }
        public static FuncResult<T> Error(string error)
        {
            return Make(default, false, error);
        }
        private static FuncResult<T> Make(T data, bool success, string error)
        {
            return new FuncResult<T>
            {
                Success = success,
                Item = data,
                ErrorMessage = error
            };

        }
    }


    public class SingleThreadPool
    {
        private Queue<Action> actions = new Queue<Action>();
        private Thread thread;
        private DateTime expireTime;
        private object lockObject = new object();
        bool threadIsAlive;
        public SingleThreadPool()
        {

        }

        public void TaskQueue(Action action)
        {
            lock (lockObject)
            {
                expireTime = DateTime.Now.AddSeconds(10);
                actions.Enqueue(action);

                if (!threadIsAlive)
                {
                    threadIsAlive = true;
                    thread = new Thread(() => { Worker(); });
                    thread.Name = "TETRA";
                    thread.Priority = System.Threading.ThreadPriority.Highest;
                    thread.IsBackground = true;
                    thread.Start();
                }
            }
        }

        private void Worker()
        {
            while (true)
            {

                Action action = null;

                lock (lockObject)
                    if (actions.Count > 0)
                        action = actions.Dequeue();

                if (action != null)
                {
                    try
                    {
                        action();
                    }
                    catch (Exception e)
                    {
                        Util.Run_mainThread(() => { Debug.LogError(e); });
                        //Debug.LogError(e);
                    }

                    expireTime = DateTime.Now.AddSeconds(10);
                }
                else
                {
                    Thread.Sleep(1);
                }

                if (DateTime.Now > expireTime)
                    break;
            }

            lock (lockObject)
            {
                threadIsAlive = false;
            }
        }
        public void Dispose()
        {
            if (threadIsAlive && thread != null)
            {
                try { thread.Abort(); } catch { }
                try { thread.DisableComObjectEagerCleanup(); } catch { }
            }
        }
    }


    public static class BinaryUtil
    {
        public static string ReadUtf8String(this BinaryReader binaryReader)
        {
            int count = binaryReader.ReadInt32();
            return Encoding.UTF8.GetString(binaryReader.ReadBytes(count));
        }
        public static List<object> ReadParams(this BinaryReader binaryReader)
        {
            List<object> _params = new List<object>();

            while (true)
            {
                byte paramType = binaryReader.ReadByte();

                if (paramType == 0)
                    break;
                switch (paramType)
                {
                    case 1://int
                        _params.Add(binaryReader.ReadInt32());
                        break;
                    case 2://float
                        _params.Add(binaryReader.ReadSingle());
                        break;
                    case 3://bool
                        _params.Add(binaryReader.ReadBoolean());
                        break;
                    case 4://string
                        _params.Add(Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32())));
                        break;
                    case 5://vector3
                        _params.Add(new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle()));
                        break;
                    case 6://vector2
                        _params.Add(new Vector2(binaryReader.ReadSingle(), binaryReader.ReadSingle()));
                        break;
                    case 7://long
                        _params.Add(binaryReader.ReadInt64());
                        break;
                    case 8://byte
                        _params.Add(binaryReader.ReadByte());
                        break;
                    case 9://FlexData
                        _params.Add(
                            FlexData.Parse(
                                JObject.Parse(Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32())))));
                        break;
                    case 10://JObject
                        _params.Add(JObject.Parse(Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32()))));
                        break;
                    case 11://JArray
                        _params.Add(JArray.Parse(Encoding.UTF8.GetString(binaryReader.ReadBytes(binaryReader.ReadInt32()))));
                        break;
                    case 12://double
                        _params.Add(binaryReader.ReadDouble());
                        break;
                    case 13://short
                        _params.Add(binaryReader.ReadInt16());
                        break;

                }
            }

            return _params;
        }
        public static void Write(this BinaryWriter binaryWriter, string data, bool asUtf8 = false)
        {
            if (asUtf8)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(data);
                binaryWriter.Write(bytes.Length);
                binaryWriter.Write(bytes);
            }
            else
                binaryWriter.Write(data);
        }

        public static void Write(this BinaryWriter binaryWriter, Vector3 data)
        {
            binaryWriter.Write(data.x);
            binaryWriter.Write(data.y);
            binaryWriter.Write(data.z);
        }
        public static Vector3 ReadVector3(this BinaryReader binaryReader)
        {
            return new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle());
        }
    }
}
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Tetra.Core;
using UnityEngine;
namespace Tetra
{
    public static class TetraPrefs
    {

        #region SaveSystem
        private static SaveData save;
        private static bool isLoaded = false;
        private static string persistentDataPath;
        private static void Init()
        {
            try
            {
                if (!isLoaded)
                {
                    persistentDataPath = Application.persistentDataPath;

#if UNITY_EDITOR
                    //Debug.Log("Application.persistentDataPath " + persistentDataPath);
#endif
                    save = new SaveData();
                    save.dicItems = new Dictionary<string, SaveData.Item>();
                    if (!Directory.Exists(persistentDataPath + "/tprefs/t/"))
                        Directory.CreateDirectory(persistentDataPath + "/tprefs/t/");

                    foreach (string p in Directory.GetFiles(persistentDataPath + "/tprefs/t/"))
                    {
                        try
                        {

                            string dKey = Path.GetFileName(p);
                            string fileData = File.ReadAllText(p);

                            save.dicItems.Add(dKey, new SaveData.Item() { dKey = dKey, dValue = fileData });

                        }
                        catch (Exception e)
                        {
                            Debug.LogError(e);
                        }
                    }

                    isLoaded = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
        }
        public static void Clear()
        {
            if (Directory.Exists(persistentDataPath + "/tprefs/"))
                Directory.Delete(persistentDataPath + "/tprefs/", true);

            isLoaded = false;
            if (save != null)
                save.dicItems.Clear();
        }
        public static bool HasKey(string key)
        {
            if (!isLoaded)
                Init();

            string dKey = Util.CalculateMD5Hash(key).ToLower();

            if (save.dicItems.ContainsKey(dKey))
                return true;
            else
                return File.Exists(persistentDataPath + "/tprefs/b/" + dKey);

        }
        public static string GetString(string key, string alter = "")
        {
            if (!isLoaded)
                Init();

            if (HasKey(key))
            {
                string dKey = Util.CalculateMD5Hash(key).ToLower();
                return save.dicItems[dKey].value;
            }
            else
                return alter;
        }
        private static object _lockObject = new object();
        public static void SetBytes(string key, byte[] value)
        {
            lock (_lockObject)
            {
                try
                {

                    string dKey = Util.CalculateMD5Hash(key).ToLower();

                    if (!Directory.Exists(persistentDataPath + "/tprefs/b/"))
                        Directory.CreateDirectory(persistentDataPath + "/tprefs/b/");

                    File.WriteAllBytes(persistentDataPath + "/tprefs/b/" + dKey, Encode(value));

                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                }
            }


        }

        public static byte[] Encode(byte[] bytes)
        {
            int count = bytes.Length;

            byte[] cBytes = new byte[count];
            for (int i = 0; i < count; i++)
                cBytes[i] = (byte)((bytes[i] + 12) % 256d);

            return cBytes;
        }
        public static byte[] Decode(byte[] bytes)
        {
            int count = bytes.Length;
            byte[] cBytes = new byte[count];

            for (int i = 0; i < count; i++)
                cBytes[i] = (byte)((bytes[i] + 244) % 256);

            return cBytes;
        }
        public static byte[] GetBytes(string key)
        {
            lock (_lockObject)
            {
                try
                {

                    string dKey = Util.CalculateMD5Hash(key).ToLower();

                    if (!Directory.Exists(persistentDataPath + "/tprefs/b/"))
                        Directory.CreateDirectory(persistentDataPath + "/tprefs/b/");

                    if (File.Exists(persistentDataPath + "/tprefs/b/" + dKey))
                    {
                        byte[] bytes = File.ReadAllBytes(persistentDataPath + "/tprefs/b/" + dKey);


                        return Decode(bytes);
                    }
                    else
                        return null;

                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                }

                return null;
            }

        }
        public static void SetString(string key, string value)
        {
            try
            {
                SaveData.Item item;

                string dKey = Util.CalculateMD5Hash(key).ToLower();

                bool needForSave = false;
                if (!isLoaded)
                    Init();

                if (HasKey(key))
                {
                    item = save.dicItems[dKey];

                    if (item.value != value)
                    {
                        item.value = value;
                        needForSave = true;
                    }
                }
                else
                {
                    item = new SaveData.Item() { dKey = dKey, value = value };
                    save.dicItems.Add(dKey, item);
                    needForSave = true;
                }

                if (needForSave)
                {
                    if (!Directory.Exists(persistentDataPath + "/tprefs/t/"))
                        Directory.CreateDirectory(persistentDataPath + "/tprefs/t/");

                    File.WriteAllText(persistentDataPath + "/tprefs/t/" + dKey, item.dValue);

                }
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }


        }

        public static void SetDouble(string key, double value)
        {
            SetString(key, value.ToString(TetraServer.formatCultureInfo));
        }
        public static void SetFloat(string key, float value)
        {
            SetString(key, value.ToString(TetraServer.formatCultureInfo));
        }
        public static void SetInt(string key, int value)
        {
            SetString(key, value.ToString());
        }
        public static void SetBool(string key, bool value)
        {
            SetString(key, value.ToString());
        }
        public static int GetInt(string key, int alter = 0)
        {
            return int.Parse(GetString(key, alter.ToString()));
        }
        public static double GetDouble(string key, double alter = 0)
        {
            return double.Parse(GetString(key, alter.ToString()), System.Globalization.NumberStyles.Float, TetraServer.formatCultureInfo);
        }
        public static bool GetBool(string key, bool alter = false)
        {
            return bool.Parse(GetString(key, alter.ToString()));
        }
        public static float GetFloat(string key, float alter = 0)
        {
            return float.Parse(GetString(key, alter.ToString()), TetraServer.formatCultureInfo);
        }

        [System.Serializable()]
        public class SaveData
        {
            public string dId;

            [System.NonSerialized()]
            public Dictionary<string, Item> dicItems = new Dictionary<string, Item>();

            [System.Serializable()]
            public class Item
            {
                public string dKey;
                public string key
                {
                    set
                    {
                        dKey = Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
                    }
                    get
                    {
                        return Encoding.UTF8.GetString(Convert.FromBase64String(dKey));
                    }
                }
                public string dValue;
                public string value
                {
                    set
                    {
                        dValue = Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
                    }
                    get
                    {
                        return Encoding.UTF8.GetString(Convert.FromBase64String(dValue));
                    }
                }
            }
        }
        #endregion

    }

}

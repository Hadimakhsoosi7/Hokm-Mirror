using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Tetra.Core;
using Tetra.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
namespace Tetra.Core
{
    public static class TetraServerHelper
    {
        public static List<TetraServer.ChatRoom> chatRooms = new List<TetraServer.ChatRoom>();

    }
}
namespace Tetra
{
    public partial class TetraServer : MonoBehaviour
    {
        public static CultureInfo formatCultureInfo = CultureInfo.CreateSpecificCulture("en-US");



        public const string SdkVersion = "1.51";
        public const int SdkNumber = 12;
        public delegate void EVENT();
        public delegate void EVENTSTR(string str);
        public delegate void ERROR(string Error, string Message, string StackTrace);

        public delegate void ONDISCONNECT(DisconnectReason reason);

        private static TetraServer _instance;

        public static void Wakeup()
        {
            CultureInfo.CurrentUICulture = formatCultureInfo;
            var i = Instance;
        }
        public static Language language { get; private set; }

        public static event EVENT OnChangeLanguage;

        public static float ServerVersion { get; private set; }

        public static bool HasLoginToken
        {
            get
            {
                return PlayerPrefs.HasKey("LOGIN_TOKEN_MAIN") && (PlayerPrefs.GetString("LOGIN_TOKEN_MAIN", "") != "");
            }
        }
        public static string LoginToken
        {
            get
            {
                return PlayerPrefs.GetString("LOGIN_TOKEN_MAIN", "");
            }
            set
            {
                PlayerPrefs.SetString("LOGIN_TOKEN_MAIN", value);
                PlayerPrefs.Save();
            }
        }

        private static string _firebaseToken { get; set; }

        private static TetraServer Instance
        {
            get 
            {
                if (_instance == null)
                {
                    _instance = new GameObject("TETRA", typeof(TetraServer)).GetComponent<TetraServer>();
                    _instance.gameObject.hideFlags = HideFlags.DontSave;
                    DontDestroyOnLoad(_instance.gameObject);

                    try
                    {
                        _instance.LoadTInitData();
                        _instance.LoadTSaveData();
                    }
                    catch (Exception e)
                    {
                        Debug.LogError(e);
                    }
                }

                return _instance;
            }
        }

        public static StoreType Store = StoreType.Cafebazaar;
        public static bool IsLowConnection { get { return Instance.gameConnection.IsLowConnection; } }

        public long sentBytes;
        public long receivedBytes;

        public static event EVENT OnConnectToServer;
        public static event EVENT OnLoginToServer;
        public static event EVENT OnForceUpdate;
        public static event ERROR OnServerError;
        public static event EVENT OnMaintenance;
        public static event EVENT OnNotFoundAccount;
        public static event EVENT OnLimitedAccount;
        public static event ONDISCONNECT OnDisconnect;

        public List<Entity> _entityes = new List<Entity>();

        public List<Market.Purchase> purchases = new List<Market.Purchase>();
        public GameConnection gameConnection { get; set; }
        public static int RateScore { get; private set; }
        public static string Nickname
        {
            get { return _nickname; }
            set
            {
                _nickname = value;

                Instance.SaveData_needForSave = true;

                if (IsOnline)
                {
                    JObject input = new JObject();
                    input["NewNickname"] = _nickname;

                    Request("Profile.ChangeNickname", input, new Action<ResponseClass>(
                        (ResponseClass login_res) =>
                        {

                        }
                    ));
                }
            }
        }
        public static FlexData Avatar { get; private set; }

        private static string _nickname;

        private static DateTime _ServerTime_utc { get; set; }
        public static DateTime ServerTime_utc
        {
            get
            {
                if (IsOnline)
                    return _ServerTime_utc + TimeSpan.FromSeconds(ServerTimer);
                else
                    return System.DateTime.UtcNow;
            }
        }
        private static float LoginTimer { get; set; }
        private static float ServerTimer { get; set; }
        public static string AccountId { get; private set; }
        public static string UniqueId { get; private set; }

        private Dictionary<string, RequestClass> requests = new Dictionary<string, RequestClass>();

        private Match CurrentSession { get; set; }
        private Lobby CurrentLobby { get; set; }
        private Action<Lobby> OnActiveLobbyAction;
        [HideInInspector]
        public List<Resource> resources = new List<Resource>();
        public static bool IsOnline { get; private set; }
        public static bool IsConnected
        { get { return Instance.gameConnection != null ? Instance.gameConnection.Status == GameConnection.ConnectionStatus.Connected : false; } }
        public static bool HasGameSession { get; set; }

        public static Match GetCurrentSessionMatch()
        {
            return Instance.CurrentSession;
        }
        public static FlexData ProfileFlexData
        {
            get
            {
                return flexDataDomains["Profile"].FlexData;
            }
        }

        public static FlexData ClientFlexData
        {
            get
            {
                return flexDataDomains["Client"].FlexData;
            }
        }


        private static Dictionary<string, DomainFlexData> flexDataDomains = new Dictionary<string, DomainFlexData>();

        private static Dictionary<string, DomainFlexData> flexDataDomains_forSync = new Dictionary<string, DomainFlexData>();

        [HideInInspector]
        public List<ABTesting.Item> abTestingItems = new List<ABTesting.Item>();

        public static double LastVersionAvailable { get; private set; }
        public static bool IsUpdateAvailable { get; private set; }

        private static double Version;


        TranslatorConfig translatorConfig;
        void Awake()
        {
            translatorConfig = Resources.Load<TranslatorConfig>("Translator");

            Avatar = new FlexData();
            Maintenance.IsMaster = true;
            double.TryParse(Application.version, System.Globalization.NumberStyles.Float, formatCultureInfo, out Version);
            LastVersionAvailable = Version;

            CurrentSession = new Match();
            CurrentSession.IdHash = -1;
            gameConnection = new GameConnection();

            try
            {
                language = (Language)Enum.Parse(typeof(Language), PlayerPrefs.GetString("tetra_language", "Farsi"));
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }

            Application.quitting += Application_quitting;

        }
        private void Start()
        {
            if (Instance != this)
                Destroy(gameObject);
        }
        private void Application_quitting()
        {
            if (gameConnection != null)
            {
                Clear(gameConnection);
#if UNITY_EDITOR
                gameConnection.Disconnect(false);
#else
                gameConnection.Disconnect(true);
#endif
            }

        }
        private void OnApplicationFocus(bool focus)
        {
            // Debug.Log("OnApplicationFocus :" + focus);
        }
        private void OnApplicationPause(bool pause)
        {
            if (Instance.gameConnection != null)
            {
                if (pause)
                    Instance.gameConnection.SetBackgroundMode(true);
                else
                    Instance.gameConnection.SetBackgroundMode(false);
            }

            //Debug.Log("OnApplicationPause :" + pause);
        }
        public static void SetHoldMode(bool Flag)
        {
            Instance.gameConnection.SetHold(Flag);
        }
        void Update()
        {
            if (Instance == this)
            {
                sentBytes = Core.Connection.SentBytes;
                receivedBytes = Core.Connection.ReceivedBytes;

                LoginTimer += Time.unscaledDeltaTime;
                ServerTimer += Time.unscaledDeltaTime;
            }

        }
        float flushTimer;
        float CheckSaveTimer;
        private void LateUpdate()
        {
            if (flushTimer > 1f / 30f)
            {
                if (flexDataDomains_forSync.Count > 0)
                {
                    SaveData_needForSave = true;

                    foreach (KeyValuePair<string, DomainFlexData> s in flexDataDomains_forSync)
                    {
                        s.Value.Update();
                    }

                    flexDataDomains_forSync.Clear();
                }

                gameConnection.Flush();

                flushTimer = 0;
            }
            flushTimer += Time.unscaledDeltaTime;


            if (CheckSaveTimer > 1f)
            {
                if (SaveData_needForSave)
                {
                    SaveTSaveData(true);
                    SaveData_needForSave = false;
#if UNITY_EDITOR
                    Debug.Log("Auto save");
#endif
                }
                CheckSaveTimer = 0;
            }
            CheckSaveTimer += Time.unscaledDeltaTime;
        }
        public static void CheckSyncClientFlexData(Action action, UnityEngine.Object Target = null)
        {
            if (flexDataDomains.TryGetValue("Client", out DomainFlexData dFD))
            {
                dFD.Update(action, Target);
            }
        }
        public static void CheckSyncProfileFlexData(Action action, UnityEngine.Object Target = null)
        {
            if (flexDataDomains.TryGetValue("Profile", out DomainFlexData dFD))
            {
                dFD.Update(action, Target);
            }
        }

        public static void SyncServerTime(Action onSynced, UnityEngine.Object Target = null)
        {
            Request("ServerTime",
                (x) =>
                {
                    _ServerTime_utc = (DateTime)x.result["ServerTime_utc"];
                    ServerTimer = 0;
                    if (onSynced != null)
                        onSynced();
                }
                , Target);
        }
        private void Clear(GameConnection gc)
        {
            gc.OnConnectedToServer -= Instance.GameConnection_onConnectedToServer;
            gc.OnDisconnect -= GameConnection_onDisconnect;
            gc.OnRecievedString -= Instance.GameConnection_onRecievedString;
            gc.OnRecievedBytes -= Instance.GameConnection_onRecievedBytes;
        }
        public static void SetAvatar(FlexData avatar)
        {
            if (avatar == null)
                avatar = new FlexData();
            Avatar = avatar;
            if (!IsOnline)
                Instance.SaveData_needForSave = true;
            JObject input = new JObject();
            input["NewAvatar"] = avatar.ToJObject().ToString();

            Request("Profile.ChangeAvatar", input, new Action<ResponseClass>(
                (ResponseClass login_res) =>
                {

                }
            ));
        }
        public static void SetRateScore(int stars)
        {
            JObject login_input = new JObject();

            login_input["stars"] = stars;
            RateScore = stars;
            Request("SetRateScore", login_input, new Action<ResponseClass>(
                (ResponseClass login_res) =>
                {

                }
            ));
        }
        /// <summary>
        /// Connect to server with config settings.
        /// </summary>
        /// 
        public static void Connect()
        {
            TetraConfig tetraConfig = Resources.Load<TetraConfig>("TetraConfig");

            if (tetraConfig != null)
            {
                Connect(tetraConfig.ServerAddress.Value, tetraConfig.Port.Value, tetraConfig.ServiceName.Value);
            }
        }
        public static void Connect(string addressOvveride)
        {
            TetraConfig tetraConfig = Resources.Load<TetraConfig>("TetraConfig");

            if (tetraConfig != null)
            {
                Connect(addressOvveride, tetraConfig.Port.Value, tetraConfig.ServiceName.Value);
            }
        }
        public static void Connect(string hostname, int port, string serviceName = null)
        {
            if (Instance.gameConnection != null)
                Instance.Clear(Instance.gameConnection);

            Instance.gameConnection = new GameConnection();
            Instance.gameConnection.Connect(hostname, port, serviceName);
            Instance.gameConnection.OnConnectedToServer += Instance.GameConnection_onConnectedToServer;
            Instance.gameConnection.OnDisconnect += GameConnection_onDisconnect;
            Instance.gameConnection.OnRecievedString += Instance.GameConnection_onRecievedString;
            Instance.gameConnection.OnRecievedBytes += Instance.GameConnection_onRecievedBytes;
        }
        public static void Disconnect(bool forceClose = false)
        {
            if (Instance.gameConnection != null)
                Instance.gameConnection.Disconnect(forceClose);
        }
        public static void Resume()
        {
            Instance.gameConnection.Resume();
        }

        private static void GameConnection_onDisconnect(DisconnectReason resone)
        {
            IsOnline = false;

            if (OnDisconnect != null)
                OnDisconnect(resone);
        }
        private void GameConnection_onRecievedBytes(byte[] bytes)
        {

            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    byte type = br.ReadByte();
                    switch (type)
                    {
                        case 10://GameSession packet
                            {
                                int sessionIdHash = br.ReadInt32();

                                byte[] payload = br.ReadBytes(br.ReadInt32());



                                if (CurrentSession.IsBind)
                                {
                                    if (gameSession != null)
                                    {
                                        if (gameSession.IdHash == sessionIdHash)
                                            gameSession.OnRecievedRowPacket(payload);
                                        else
                                            Debug.LogError("Game session hash error : server :" + sessionIdHash + " , client :" + CurrentSession.IdHash);
                                    }
                                }
                                else
                                {
                                    CurrentSession.PacketBuffer.Add(new Match.Buffer() { bytes = payload, IdHash = sessionIdHash });
                                }
                            }
                            break;
                        case 2://RPC Respone

                            string requestId = br.ReadString();//RPC Respone
                            bool success = br.ReadBoolean();
                            string error = br.ReadString();
                            int valueBytesCount = br.ReadInt32();

                            RPCCallBack callBack = new RPCCallBack();
                            // rPCCallBack.Success = success;
                            callBack.Error = error;
                            callBack.Success = success;
                            callBack.Value = System.Text.Encoding.UTF8.GetString(br.ReadBytes(valueBytesCount));
                            Entity.RPCCallBack(requestId, callBack);
                            break;
                    }
                }
            }
        }

        private void GameConnection_onRecievedString(string message)
        {
            JObject jObject = JObject.Parse(message);

            string type = (string)jObject["type"];

            switch (type)
            {
                case "Response":
                    {
                        string id = (string)jObject["data"]["id"];

                        RequestClass requestClass;
                        if (requests.TryGetValue(id, out requestClass))
                        {
                            requests.Remove(id);

                            ResponseClass respose = new ResponseClass()
                            {
                                result = (JObject)jObject["data"]["result"],
                                delay = DateTime.Now - requestClass.datetime
                            };
                            try
                            {
                                requestClass.action(respose);
                            }
                            catch (Exception e)
                            {
                                Debug.LogError(e);
                            }
                        }
                    }
                    break;
                case "Request":
                    {
                        StartCoroutine(IERequest((string)jObject["Name"], (string)jObject["Id"], (JObject)jObject["Input"]));
                    }
                    break;
                #region Clan
                case "Clan.Set":
                    {
                        Clan.InitData(true, (JObject)jObject["Data"]);
                    }
                    break;
                case "Clan.UnSet":
                    {
                        Clan.InitData(false, null);
                    }
                    break;
                case "Clan"://Internal messages
                    {
                        if (Clan.Exist)
                        {
                            Clan.OnRecivedRawPacket((string)jObject["Data"]["Type"], (JObject)jObject["Data"]["Data"]);
                        }
                    }
                    break;
                #endregion
                #region ChatRoom
                case "chatRoom.internal":
                    {
                        string roomId = (string)jObject["roomId"];
                        string dataType = (string)jObject["dataType"];
                        JObject data = (JObject)jObject["data"];

                        var room = TetraServerHelper.chatRooms.FirstOrDefault(i => i.Id == roomId);
                        if (room != null)
                            room._InternalPacket(dataType, data);
                    }
                    break;
                #endregion
                #region Friend
                case "Friends"://Internal messages
                    {
                        Friends.___RAW_PACKET___((string)jObject["Data"]["Type"], (JObject)jObject["Data"]["Data"]);
                    }
                    break;
                #endregion
                #region Inbox
                case "Inbox.RawData"://Internal messages
                    {
                        Inbox.___RAW_PACKET___((string)jObject["Data"]["Type"], (JObject)jObject["Data"]["Data"]);
                    }
                    break;
                #endregion
                #region Lobby

                case "Lobby.Set":
                    if (CurrentLobby == null)
                    {
                        CurrentLobby = Lobby.Parse((JObject)jObject["Data"]);
                        if (OnActiveLobbyAction != null)
                        {
                            try
                            {
                                OnActiveLobbyAction(CurrentLobby);
                            }
                            catch (Exception e)
                            {
                                Debug.LogError(e);
                            }

                            OnActiveLobbyAction = null;
                        }
                    }
                    else
                    {
                        CurrentLobby._OnSwitch((JObject)jObject["Data"]);
                    }
                    break;
                case "Lobby":
                    if (CurrentLobby != null)
                    {
                        CurrentLobby.OnRecievedData((JObject)jObject["Data"]);

                    }
                    break;
                case "Lobby.UnSet":
                    if (CurrentLobby != null)
                    {
                        CurrentLobby = null;
                    }
                    break;
                #endregion
                #region Resources
                case "Resource.Set":
                    {
                        string resourceName = (string)jObject["ResourceName"];
                        float beforValue = (float)jObject["BeforValue"];
                        float afterValue = (float)jObject["AfterValue"];

                        //r.OnChange(prevVal, Value, Modifier.Clinet, Desc);
                        Resource r = Resource.GetResource(resourceName);
                        r.sValue.Value = afterValue;
                        r.OnChange(beforValue, afterValue, Modifier.Server, "");
                    }
                    break;
                case "Resource.Reset":
                    {
                        JObject Data = (JObject)jObject["Data"];

                        string resourceName = (string)Data["Name"];
                        float value = (float)Data["ResetTo"];
                        Resource r = Resource.GetResource(resourceName);

                        if (r.ResetTimeLife != Resource.TimeLife.Permanent)
                        {
                            r.ResetAtDateTime = (DateTime)Data["ResetAtDatetime"];
                            r.sResetFromValue.Value = (float)Data["ResetFrom"];
                            r.sResetToValue.Value = (float)Data["ResetTo"];
                        }
                        r.sValue.Value = value;
                        r.OnChange(r.sResetFromValue.Value, r.sValue.Value, Modifier.Server, "");

                    }
                    break;

                case "Resource.Earn":
                    {
                        string resourceName = (string)jObject["ResourceName"];
                        float beforValue = (float)jObject["BeforValue"];
                        float Value = (float)jObject["Value"];
                        Resource r = Resource.GetResource(resourceName);

                        r.sValue.Value += Value;
                        r.OnChange(beforValue, r.sValue.Value, Modifier.Server, "");

                    }
                    break;
                #endregion
                #region FlexData
                case "FlexData.Update":
                    {
                        string domain = (string)jObject["DomainName"];
                        JObject diff = (JObject)jObject["Diff"];
                        if (flexDataDomains.ContainsKey(domain))
                            flexDataDomains[domain].FlexData.Combine(diff, false);
                    }
                    break;
                #endregion
                #region Entity
                case "Entity.Update":
                    {
                        string Name = (string)jObject["Name"];
                        string Group = (string)jObject["Group"];
                        string json = (string)jObject["Data"];

                        if (json != null)
                        {
                            Entity updateEntity = Entity.Parse(JObject.Parse(json));

                            Entity e = _entityes.Find(i => i.name == updateEntity.name && i.group == updateEntity.group);

                            if (e != null)
                            {
                                e.properties = updateEntity.properties;
                            }
                            else
                            {
                                e = updateEntity;
                                _entityes.Add(updateEntity);
                            }

                            e._SetOnUpdate();
                        }
                        else
                        {
                            Entity entity = _entityes.Find(i => i.name == Name && i.group == Group);
                            if (entity != null)
                            {
                                _entityes.Remove(entity);
                                entity._SetOnRemove();
                            }

                        }

                    }
                    break;
                #endregion
                #region Timer
                case "Timer.OnFinished":
                    {
                        string Id = (string)jObject["data"]["id"];
                        Debug.Log("On Finished timer : " + Id);
                    }
                    break;
                #endregion
                #region Error
                case "OnError":
                    {
                        string Error = (string)jObject["Error"];
                        string Message = (string)jObject["Message"];
                        string StackTrace = (string)jObject["StackTrace"];
                        Debug.Log("On server error : \n Message :" + Message + "\n StackTrace :" + StackTrace);
                        if (OnServerError != null)
                            OnServerError(Error, Message, StackTrace);
                    }
                    break;
                #endregion
                #region Invite
                case "Invite":
                    Invite.OnRecivedRawPacket((string)jObject["subType"], jObject);
                    break;
                #endregion
                #region Maintenance

                case "Maintenance.Start":
                    Maintenance.Desc = (string)jObject["data"]["Desc"];
                    try
                    {
                        Maintenance.LDesc = LString.Parse(Maintenance.Desc);
                    }
                    catch { }

                    Maintenance.EndDateTime = (DateTime)jObject["data"]["EndDateTime"];
                    Maintenance.InMaintenance = true;
                    Maintenance.StartMaintenance();
                    break;
                case "Maintenance.Stop":
                    Maintenance.InMaintenance = false;
                    Maintenance.StopMaintenance();
                    break;
                case "Maintenance.ChangeMasterServer":
                    string instanceId = (string)jObject["MasterInstanceId"];
                    Maintenance.ChangeMasterServer(instanceId);
                    break;

                    #endregion
            }
        }
        private IEnumerator IERequest(string Name, string Id, JObject Input)
        {
            string Result = null;
            string Error = null;
            switch (Name)
            {
                case "WebRequest:GET":

                    using (UnityWebRequest webRequest = UnityWebRequest.Get((string)Input["Url"]))
                    {
                        webRequest.SetRequestHeader("Content-Type", "application/json");
                        webRequest.SetRequestHeader("Accept", "text/json");
                        yield return webRequest.SendWebRequest();

                        if (webRequest.isNetworkError || webRequest.isHttpError)
                        {
                            Error = webRequest.error;
                        }
                        else
                        {
                            Result = webRequest.downloadHandler.text;
                        }
                    }
                    break;
                default:
                    Error = "NotFoundRequestName";
                    break;
            }


            JObject packet = new JObject();
            packet["type"] = "Response";

            packet["Data"] = new JObject();
            packet["Data"]["Id"] = Id;
            packet["Data"]["Result"] = Result;
            packet["Data"]["Error"] = Error;

            Instance.gameConnection.Send(packet.ToString(), true, true);

            yield return true;
        }

        private void Process_Register()
        {
            TetraConfig tetraConfig = Resources.Load<TetraConfig>("TetraConfig");

            JObject Input = new JObject();
            if (tetraConfig != null)
            {
                Input["BuildName"] = tetraConfig.BuildName.Value;
                Input["ApiKey"] = tetraConfig.ApiKey.Value;
            }
            Input["Device"] = GetDeviveJsonObject();
            Input["Language"] = language.ToString();
            Input["Version"] = GetVersion();//double.Parse(ShareResource.instance.Version.Value);
            Input["Store"] = Store.ToString();
            Input["TetraId"] = Util.GetTetraId();
            Input["DeviceModelUniqueName"] = Util.GetDeviceModelUniqueName();
            Input["PackageName"] = Application.identifier;
            Input["SdkVersion"] = SdkVersion;

            Request("Register", Input, new Action<ResponseClass>(
                (ResponseClass res) =>
                {
                    string loginToken = (string)res.result["LoginToken"];

                    LoginToken = loginToken;


                    Process_Login();
                }
            ));
        }

        private JObject GetDeviveJsonObject()
        {
            JObject device = new JObject();
            device["DeviceId"] = SystemInfo.deviceUniqueIdentifier;
            device["Name"] = SystemInfo.deviceName;
            device["Model"] = SystemInfo.deviceModel;
            device["Platform"] = Application.platform.ToString();
            device["MemSize"] = SystemInfo.systemMemorySize;
            device["BatteryLevel"] = SystemInfo.batteryLevel;
            device["BatteryStatus"] = SystemInfo.batteryStatus.ToString();
            device["SystemLanguage"] = Application.systemLanguage.ToString();

            device["supportsGyroscope"] = SystemInfo.supportsGyroscope;
            device["supportsLocationService"] = SystemInfo.supportsLocationService;
            device["supportsVibration"] = SystemInfo.supportsVibration;
            device["supportsAudio"] = SystemInfo.supportsAudio;
            device["graphicsDeviceVendor"] = SystemInfo.graphicsDeviceVendor;
            device["graphicsShaderLevel"] = SystemInfo.graphicsShaderLevel;
            device["processorFrequency"] = SystemInfo.processorFrequency;
            device["processorCount"] = SystemInfo.processorCount;
            device["processorManufacturer"] = SystemInfo.processorManufacturer;
            device["processorModel"] = SystemInfo.processorModel;
            device["processorType"] = SystemInfo.processorType;
            device["deviceType"] = SystemInfo.deviceType.ToString();

            return device;
        }
        private double GetVersion()
        {
            return double.Parse(Application.version, System.Globalization.NumberStyles.Float, formatCultureInfo);
        }

        private void Process_Login()
        {
            TetraConfig tetraConfig = Resources.Load<TetraConfig>("TetraConfig");

            JObject Input = new JObject();
            if (tetraConfig != null)
            {
                Input["BuildName"] = tetraConfig.BuildName.Value;
                Input["ApiKey"] = tetraConfig.ApiKey.Value;
            }

            Input["LoginToken"] = LoginToken;
            Input["Language"] = language.ToString();
            Input["Device"] = GetDeviveJsonObject();
            Input["Version"] = GetVersion();
            Input["Store"] = Store.ToString();
            Input["TetraId"] = Util.GetTetraId();
            Input["DeviceModelUniqueName"] = Util.GetDeviceModelUniqueName();
            Input["PackageName"] = Application.identifier;
            Input["SdkVersion"] = SdkVersion;

            #region OfflineSync
            try
            {
                SaveTSaveData();
                LoadTSaveData();
            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
            JObject OfflineData = new JObject();

            OfflineData["SaveId"] = (string)LastLoadedSaveData["SaveId"];
            OfflineData["SaveNumberId"] = (string)LastLoadedSaveData["SaveNumberId"];
            OfflineData["DateTime"] = (string)LastLoadedSaveData["DateTime"];

            OfflineData["AccountId"] = (string)LastLoadedSaveData["AccountId"];
            OfflineData["Avatar"] = (string)LastLoadedSaveData["Avatar"];
            OfflineData["Nickname"] = (string)LastLoadedSaveData["Nickname"];
            OfflineData["DiffFlexData.Profile"] = (JObject)LastLoadedSaveData["LocalChangesFlexData.Profile"];
            OfflineData["DiffFlexData.Client"] = (JObject)LastLoadedSaveData["LocalChangesFlexData.Client"];
            OfflineData["Resources"] = (JArray)LastLoadedSaveData["Resources"];

            OfflineData["Versions"] = (JObject)LastLoadedSaveData["Versions"];


            Input["OfflineData"] = OfflineData;

            #endregion

            Request("Login", Input, new Action<ResponseClass>(
                (ResponseClass login_res) =>
                {
                    LoginTimer = 0;
                    ServerTimer = 0;
                    LastVersionAvailable = (double)login_res.result["HighestAvailableVersion"];

                    if (login_res.result["SaveNumberId"] != null)
                        SaveNumberId = (int)login_res.result["SaveNumberId"];

                    if (tetraConfig != null)
                        IsUpdateAvailable = tetraConfig.Version.Value < LastVersionAvailable;
                    else
                        IsUpdateAvailable = false;

                    switch ((string)login_res.result["Status"])
                    {
                        case "Success":

                            if (Maintenance.InMaintenance)
                                Maintenance.StopMaintenance();
                            Process_GetContent();
                            break;
                        case "ForceUpdate":

                            if (OnForceUpdate != null)
                                OnForceUpdate();
                            else
                                Debug.LogWarning("ForceUpdate");

                            break;
                        case "Maintenance":

                            Maintenance.InMaintenance = (bool)login_res.result["Maintenance"]["InMaintenance"];

                            if (Maintenance.InMaintenance)
                            {
                                Maintenance.Desc = (string)login_res.result["Maintenance"]["Desc"];
                                try
                                {
                                    Maintenance.LDesc = LString.Parse(Maintenance.Desc);
                                }
                                catch { }

                                Maintenance.EndDateTime = (DateTime)login_res.result["Maintenance"]["EndDateTime"];
                                Maintenance.InMaintenance = true;
                                Maintenance.StartMaintenance();
                            }

                            if (OnMaintenance != null)
                                OnMaintenance();

                            break;
                        case "ServerError":
                            ServerErrorDisconnect();
                            break;
                        case "NotFoundAccount":
                            if (OnNotFoundAccount != null)
                                OnNotFoundAccount();
                            else
                                Debug.LogWarning("NotFoundAccount");
                            break;
                        case "LimitedAccount":
                            if (OnLimitedAccount != null)
                                OnLimitedAccount();
                            else
                                Debug.LogWarning("LimitedAccount");
                            break;

                        default:
                            //Debug.Log((string)login_res.result["Status"]);
                            break;
                    }
                }
            ));
        }

        private void ServerErrorDisconnect()
        {
            try
            {
                OnDisconnect(DisconnectReason.ServerError);

            }
            catch (Exception e)
            {
                throw e;
            }
            finally
            {
                Disconnect();
            }
        }
        private void Process_GetContent()
        {
            Request("Content", new Action<ResponseClass>(
                (ResponseClass content_res) =>
                {
                    var jArrayEntities = JArray.Parse((string)content_res.result["Entities"]);



                    _nickname = (string)content_res.result["Nickname"];
                    var av = (string)content_res.result["Avatar"];
                    try { Avatar = FlexData.Parse(JObject.Parse(av)); } catch { Avatar = new FlexData(); }
                    AccountId = (string)content_res.result["AccountId"];
                    UniqueId = (string)content_res.result["UniqueId"];

                    RateScore = content_res.result.AsIntDef("RateStars", -1);
                    TetraServerHelper.chatRooms.Clear();

                    ServerVersion = float.Parse((string)content_res.result["ServerVersion"], formatCultureInfo);

                    _entityes = new List<Entity>();
                    foreach (JObject j in jArrayEntities)
                    {
                        _entityes.Add(Entity.Parse(j));
                    }
                    Market.ShopProducts = new List<Market.Product>();
                    foreach (JObject j in JArray.Parse((string)content_res.result["StoreProducts"]))
                    {
                        Market.ShopProducts.Add(Market.Product.Parse(j));
                    }

                    Invite.InvitedMembers = new List<MemberInvited>();
                    //InviteMembers
                    if (content_res.result["InvitedMemebers"] != null)
                        foreach (JObject j in (JArray)content_res.result["InvitedMemebers"])
                        {
                            Invite.InvitedMembers.Add(MemberInvited.Parse(j));
                        }

                    if (content_res.result["Inviter"] != null)
                        Invite.MyInviter = MemberInvited.Parse((JObject)content_res.result["Inviter"]);

                    //Frinds...........................................
                    if (content_res.result["FriendMembers"] != null)
                    {
                        Friends.Members = new List<Friends.Friend>();
                        foreach (JObject j in (JArray)content_res.result["FriendMembers"])
                        {
                            Friends.Members.Add(Friends.Friend.Parse(j));
                        }
                    }
                    //InBoxGameRequests ...........................................
                    if (content_res.result["InboxGameRequests"] != null)
                    {
                        Friends.InboxGameRequests = new List<Friends.GameRequest>();
                        foreach (JObject j in (JArray)content_res.result["InboxGameRequests"])
                        {
                            Friends.InboxGameRequests.Add(Friends.GameRequest.Parse(j));
                        }
                    }

                    //Inbox
                    if (content_res.result["Inbox"] != null)
                    {
                        Inbox.InboxMessages = (int)content_res.result["Inbox"]["messageCount"];
                        Inbox.UnreadMessages = (int)content_res.result["Inbox"]["unreadMessageCount"];
                    }

                    if (content_res.result["InBoxFriendRequestCount"] != null)
                    {
                        Friends.InBoxFriendRequestCount = (int)content_res.result["InBoxFriendRequestCount"];
                    }
                    /////////////////////////////////////////////////
                    if (content_res.result["phoneNumber"] != null)
                    {
                        PhoneNumber.phoneNumber = (string)content_res.result["phoneNumber"];
                        PhoneNumber.isVerifyPhoneNumber = (bool)content_res.result["isVerifyPhoneNumber"];
                    }
                    else
                    {
                        PhoneNumber.phoneNumber = null;
                        PhoneNumber.isVerifyPhoneNumber = false;
                    }

                    if (content_res.result["GameSession"].HasValues)
                    {
                        HasGameSession = true;
                        Instance.CurrentSession.Id = (string)content_res.result["GameSession"]["Id"];
                        Instance.CurrentSession.Config = MatchConfig.Parse((JObject)content_res.result["GameSession"]["Config"]);

                    }
                    else
                    {
                        HasGameSession = false;
                    }


                    flexDataDomains.Clear();

                    DomainFlexData domain = new DomainFlexData()
                    {
                        DomainName = "Client"
                    };

                    domain.Init((JObject)content_res.result["FlexData.Client"]);
                    flexDataDomains.Add(domain.DomainName, domain);

                    domain = new DomainFlexData()
                    {
                        DomainName = "Profile"
                    };
                    domain.Init((JObject)content_res.result["FlexData.Profile"]);
                    flexDataDomains.Add(domain.DomainName, domain);


                    _ServerTime_utc = (DateTime)content_res.result["ServerTime_utc"];
                    ServerTimer = 0;

                    JArray resourcesArray = (JArray)content_res.result["Resources.Detail"];
                    this.resources.Clear();
                    foreach (var res in resourcesArray)
                    {
                        Resource resource = new Resource()
                        {
                            Name = (string)res["Name"],
                            sValue = new SFloat((float)res["Value"]),
                            sResetFromValue = new SFloat(0),
                            sResetToValue = new SFloat(0)
                        };
                        resource.ResetTimeLife = (Resource.TimeLife)(int)res["TimeLife"];

                        if (resource.ResetTimeLife != Resource.TimeLife.Permanent)
                        {
                            resource.ResetAtDateTime = (DateTime)res["ResetAtDatetime"];
                            resource.sResetFromValue.Value = (float)res["ResetFrom"];
                            resource.sResetToValue.Value = (float)res["ResetTo"];
                        }

                        this.resources.Add(resource);
                    }

                    JArray aBTestings = (JArray)content_res.result["ABTestings"];
                    this.abTestingItems.Clear();
                    foreach (JObject c in aBTestings)
                    {
                        if (!Enum.TryParse((string)c["Group"], out ABTesting.GroupType groupType))
                        {
                            groupType = ABTesting.GroupType.None;
                        }

                        this.abTestingItems.Add(new ABTesting.Item() { Name = (string)c["Name"], Group = groupType, Dimension = (string)c["Dimension"] });
                    }


                    GooglePlay.IsConnect = (bool)content_res.result["GooglePlay"]["Exist"];

                    if (GooglePlay.IsConnect)
                    {
                        GooglePlay.CurrentEmail = (string)content_res.result["GooglePlay"]["Email"];
                        GooglePlay.CurrentUserId = (string)content_res.result["GooglePlay"]["UserId"];
                    }
                    else
                    {
                        GooglePlay.CurrentEmail = null;
                        GooglePlay.CurrentUserId = null;
                    }

                    Clan.Members = new List<Clan.MemeberInClan>();
                    Clan.Messages = new List<Clan.MessageInClan>();


                    if (content_res.result["Clan"] != null)
                    {
                        JObject clanJObject = (JObject)content_res.result["Clan"];

                        if ((bool)clanJObject["Exist"])
                            Clan.InitData(true, (JObject)clanJObject["Data"]);
                        else
                            Clan.InitData(false, null);
                    }

                    IsOnline = true;

                    Application.RequestAdvertisingIdentifierAsync(new Application.AdvertisingIdentifierCallback((AdId, EnableTracking, err) =>
                    {

                        JObject packet = new JObject();
                        packet["type"] = "Advertisement.SetId";

                        packet["EnableTracking"] = EnableTracking;
                        packet["AdId"] = EnableTracking ? AdId : "OFF";

                        Instance.gameConnection.Send(packet.ToString(), true, true);

                    }));


                    SaveTInitDate();


                    if (OnLoginToServer != null)
                        OnLoginToServer();

                }
            ));
        }

        private void GameConnection_onConnectedToServer()
        {
            Maintenance.IsMaster = true;
            if (OnConnectToServer != null)
                OnConnectToServer();


            if (HasLoginToken)
                Process_Login();
            else
                Process_Register();
        }

        private GameSessionBase gameSession;

        public static bool BindSession(GameSessionBase gameSession)
        {

            if (IsOnline)
            {
                gameSession.Id = Instance.CurrentSession.Id;
                gameSession.IdHash = Util.CalculateHash(gameSession.Id);
                gameSession.MatchConfig = Instance.CurrentSession.Config;
                Instance.gameSession = gameSession;
                Instance.CurrentSession.IsBind = true;

                foreach (Match.Buffer buffer in Instance.CurrentSession.PacketBuffer)
                {
                    if (buffer.IdHash == gameSession.IdHash)
                        gameSession.OnRecievedRowPacket(buffer.bytes);
                    else
                        Debug.LogError("Game session hash error : server :" + buffer.IdHash + " , client :" + gameSession.IdHash);
                }

                return true;
            }
            else
            {
                return false;
            }
        }
        public static void UnBuindSession(GameSessionBase gameSessionBase)
        {
            Instance.CurrentSession = new Match();
        }
        public static void Send(byte[] bytes, bool compress, bool AddToFlush = false)
        {
            Instance.gameConnection.Send(bytes, compress, AddToFlush);
        }

        public static void Send(string message, bool compress, bool AddToFlush = false)
        {
            Instance.gameConnection.Send(message, compress, AddToFlush);
        }
        public static void Flush()
        {
            Instance.gameConnection.Flush();
        }

        public static void Request(string Name, Action<ResponseClass> onResponse, UnityEngine.Object Target = null)
        {
            Request(Name, new JObject(), onResponse, Target);
        }

        public static void Request(string Name, JObject input, Action<ResponseClass> onResponse, UnityEngine.Object Target = null)
        {
            string id = Util.CalculateMD5Hash(Guid.NewGuid().ToString()).Substring(0, 10);
            JObject packet = new JObject();
            packet["type"] = "Request";

            packet["data"] = new JObject();
            packet["data"]["name"] = Name;
            packet["data"]["id"] = id;
            packet["data"]["input"] = input;

            Instance.requests.Add(id, new RequestClass()
            {
                action = onResponse,
                datetime = DateTime.Now,
                Target = Target
            });
            //Debug.Log("Request " + Name + ": " + packet.ToString());

            Instance.gameConnection.Send(packet.ToString(), true, true);

        }

        public static void DevTools(string ToolsName, string Value)
        {
            JObject login_input = new JObject();
            login_input["ToolName"] = ToolsName;

            login_input["Value"] = Value;

            Request("DevTools", login_input, new Action<ResponseClass>(
                (ResponseClass login_res) =>
                {

                }
            ));
        }

        public static void ChangeLanguage(Language lan)
        {
            language = lan;
            PlayerPrefs.SetString("tetra_language", lan.ToString());
            PlayerPrefs.Save();
            JObject Input = new JObject();
            Input["Language"] = language.ToString();

            Request("Profile.SetLanguage", Input,
                (ResponseClass Response) =>
                {

                }
                , Instance.gameObject);

            if (OnChangeLanguage != null)
                OnChangeLanguage();
        }


        #region OFFLINE_MODE
        private void LoadTInitData()
        {
            JObject initData;
            if (TetraPrefs.HasKey("_____tid______"))
            {
                initData = JObject.Parse(System.Text.Encoding.UTF8.GetString(TetraPrefs.GetBytes("_____tid______")));
            }
            else
            {
                var item = Resources.Load<TextAsset>("TetraOfflineData");
                if (item != null)
                    initData = JObject.Parse(System.Text.Encoding.UTF8.GetString(TetraPrefs.Decode(item.bytes)));
                else
                    initData = null;
            }

            if (initData != null)
            {
                flexDataDomains.Clear();
                DomainFlexData domain = new DomainFlexData()
                {
                    DomainName = "Client"
                };

                domain.Init(new JObject());
                flexDataDomains.Add(domain.DomainName, domain);
                domain = new DomainFlexData()
                {
                    DomainName = "Profile"
                };
                domain.Init(new JObject());
                flexDataDomains.Add(domain.DomainName, domain);

                Instance._entityes = new List<Entity>();

                foreach (JObject j in (JArray)initData["Entities"])
                    Instance._entityes.Add(Entity.Parse(j));
            }
        }
        private FlexData FDTetraIdsVersions = new FlexData();


        private static object _Lock_SaveTInitData = new object();
        private void SaveTInitDate()
        {
            JObject InitData = new JObject();

            InitData["AccountId"] = AccountId;
            InitData["ServerTime"] = ServerTime_utc;
            InitData["SDKVersion"] = SdkVersion;
            InitData["SDKNumber"] = SdkNumber;



            JArray entitiesJArray = new JArray();
            foreach (var i in Instance._entityes)
                entitiesJArray.Add(i.ToJObject());

            InitData["Entities"] = entitiesJArray;

            //string rawData = InitData.ToString();
            // byte[] convertData = System.Text.Encoding.UTF8.GetBytes(rawData);

            Thread t = new Thread(() =>
            {
                try
                {
                    string rawData = InitData.ToString();
                    byte[] convertData = System.Text.Encoding.UTF8.GetBytes(rawData);

                    TetraPrefs.SetBytes("_____tid______", convertData);
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                }
            });
            t.Start();
#if UNITY_EDITOR
            {
                string rawData = InitData.ToString();
                byte[] convertData = System.Text.Encoding.UTF8.GetBytes(rawData);

                File.WriteAllBytes("Assets/TetraSDK/GameServer/Resources/TetraOfflineData.bytes", TetraPrefs.Encode(convertData));
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
#endif
        }
        public bool SaveData_needForSave { get; private set; }

        private void SaveTSaveData(bool OnThread = false)
        {
            FDTetraIdsVersions[Util.CalculateMD5Hash("TETRA" + Util.GetTetraId())]["Version"].asFloat = (float)Version;

            JObject SaveData = new JObject();
            SaveData["SaveId"] = Guid.NewGuid().ToString();
            SaveData["DateTime"] = System.DateTime.UtcNow.ToString(formatCultureInfo);

            SaveData["SaveNumberId"] = SaveNumberId;

            SaveData["AccountId"] = AccountId;
            SaveData["UniqueId"] = UniqueId;
            SaveData["Nickname"] = Nickname;
            SaveData["Avatar"] = Avatar?.ToJObject()?.ToString();

            SaveData["Versions"] = FDTetraIdsVersions.ToJObject();


            SaveData["FlexData.Profile"] = ProfileFlexData.ToJObject();
            SaveData["FlexData.Client"] = ClientFlexData.ToJObject();

            SaveData["LocalChangesFlexData.Profile"] = flexDataDomains["Profile"].LocalSyncDiffData;
            SaveData["LocalChangesFlexData.Client"] = flexDataDomains["Client"].LocalSyncDiffData;

            SaveData["LastVersionAvailable"] = LastVersionAvailable;



            JArray jArray = new JArray();
            foreach (var i in resources)
            {
                jArray.Add(i.ToJObject());
            }

            SaveData["Resources"] = jArray;


            if (OnThread)
            {
                Thread thread = new Thread(() =>
                {
                    lock (_Lock_SaveTInitData)
                    {
                        string rawData = SaveData.ToString();
                        TetraPrefs.SetBytes("_____tsd______", System.Text.Encoding.UTF8.GetBytes(rawData));
                    }

                });
                thread.Start();
            }
            else
            {
                string rawData = SaveData.ToString();
                lock (_Lock_SaveTInitData)
                {
                    TetraPrefs.SetBytes("_____tsd______", System.Text.Encoding.UTF8.GetBytes(rawData));
                }
            }
        }
        private JObject LastLoadedSaveData = new JObject();
        private int SaveNumberId { get; set; }
        private static object _Lock_SaveTSaveData = new object();
        private void LoadTSaveData()
        {
            JObject flexData_client;
            JObject flexData_profile;

            JObject flexData_client_localChanges = null;
            JObject flexData_profile_localChanges = null;

            if (TetraPrefs.HasKey("_____tsd______"))
            {
                byte[] d = TetraPrefs.GetBytes("_____tsd______");

                JObject SaveData;
                if (d != null)
                    SaveData = JObject.Parse(System.Text.Encoding.UTF8.GetString(d));
                else
                    SaveData = new JObject();

                AccountId = (string)SaveData["AccountId"];
                UniqueId = (string)SaveData["UniqueId"];
                _nickname = (string)SaveData["Nickname"];
                var av = (string)SaveData["Avatar"];
                try { Avatar = FlexData.Parse(JObject.Parse(av)); } catch { Avatar = new FlexData(); }
                SaveNumberId = (int)SaveData["SaveNumberId"];
                flexData_client = (JObject)SaveData["FlexData.Client"];
                flexData_profile = (JObject)SaveData["FlexData.Profile"];


                flexData_profile = Util.CombineJson(flexData_profile, (JObject)SaveData["LocalChangesFlexData.Profile"]);
                flexData_client = Util.CombineJson(flexData_client, (JObject)SaveData["LocalChangesFlexData.Client"]);

                flexData_profile_localChanges = (JObject)SaveData["LocalChangesFlexData.Profile"];
                flexData_client_localChanges = (JObject)SaveData["LocalChangesFlexData.Client"];

                FDTetraIdsVersions = FlexData.Parse((JObject)SaveData["Versions"]);

                LastLoadedSaveData = SaveData;

                this.resources.Clear();
                foreach (var res in (JArray)SaveData["Resources"])
                {
                    Resource resource = new Resource((float)res["OfflineDelta"])
                    {
                        Name = (string)res["Name"],
                        sValue = new SFloat((float)res["Value"]),
                        sResetFromValue = new SFloat(0),
                        sResetToValue = new SFloat(0)
                    };
                    this.resources.Add(resource);
                }
#if UNITY_EDITOR
                //Debug.Log("Loaded saveData " + SaveData.ToString());
#endif

            }
            else
            {
                flexData_client = new JObject();
                flexData_profile = new JObject();

                flexData_profile_localChanges = new JObject();
                flexData_client_localChanges = new JObject();

                LastLoadedSaveData = new JObject();
            }

            flexDataDomains.Clear();

            DomainFlexData domain = new DomainFlexData()
            {
                DomainName = "Client"
            };
            domain.Init(flexData_client);
            domain.LocalSyncDiffData = flexData_client_localChanges;
            flexDataDomains.Add(domain.DomainName, domain);

            domain = new DomainFlexData()
            {
                DomainName = "Profile"
            };
            domain.Init(flexData_profile);
            domain.LocalSyncDiffData = flexData_profile_localChanges;
            flexDataDomains.Add(domain.DomainName, domain);

        }
        #endregion

        private void OnDestroy()
        {
            _instance = null;
        }
        public static class Translator
        {
            public static LString Get(string key)
            {
                if (Instance.translatorConfig != null)
                {
                    var i = Instance.translatorConfig.Get(key);

                    if (i != null)
                    {
                        return new LString() { Arabic = i.Arabic, Deutsch = i.Deutsch, English = i.English, Farsi = i.Farsi, French = i.French, Russian = i.Russian, Spanish = i.Spanish };
                    }
                    else
                    {
                        return new LString(key);
                    }
                }
                else
                    return null;
            }
            [Obsolete()]
            public static LString GetLstring(string Key)
            {
                return Get(Key);
            }
        }

        void OnApplicationQuit()
        {
            if (Instance == this)
            {
                SaveTSaveData();

                _instance = null;

                _nickname = "";
                IsOnline = false;
                HasGameSession = false;
            }
        }
    }


    public enum Status
    {
        Faild,
        Success,
    }



}
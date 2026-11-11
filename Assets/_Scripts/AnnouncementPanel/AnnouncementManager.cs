using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Tetra;
using UnityEngine;
using UnityEngine.Networking; // اضافه شد

public class AnnouncementData
{
    public bool isActive;
    public string title;
    public string subtitle;
    public string message;
    public string imageUrl;
    public bool isButtonActive;
    public string buttonText;
    public string buttonUrl;
    public string buttonColor;
}

public class AnnouncementManager : MonoBehaviour
{
    private static AnnouncementManager downloadHost;

    // Keep the host in this existing script so new-file import state cannot
    // prevent either manager from compiling. Static callers remain unchanged.
    public static void RunDownload(IEnumerator routine)
    {
        if (downloadHost == null)
        {
            var host = new GameObject("PanelDownloadHost");
            DontDestroyOnLoad(host);
            downloadHost = host.AddComponent<AnnouncementManager>();
        }
        downloadHost.StartCoroutine(routine);
    }

    public static IEnumerator DownloadPanelTexture(string url, Action<Texture2D> completed)
    {
#if UNITY_EDITOR
        // Editor's native Curl/TLS transport can fail while Windows can reach
        // the same URL. Try the managed transport with normal TLS validation.
        using (var client = new System.Net.Http.HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(25);
            var task = client.GetByteArrayAsync(url);
            while (!task.IsCompleted) yield return null;
            if (!task.IsCanceled && !task.IsFaulted)
            {
                var texture = new Texture2D(2, 2);
                if (texture.LoadImage(task.Result))
                {
                    GameLog.Log("[PanelImage] Editor managed download succeeded: " + url);
                    completed(texture);
                    yield break;
                }
                Destroy(texture);
                GameLog.LogWarning("[PanelImage] URL did not return a decodable image: " + url);
            }
            else GameLog.LogWarning("[PanelImage] Editor managed transport failed: " +
                (task.Exception?.GetBaseException().Message ?? "request canceled") + "; URL=" + url);
        }
#endif
        // Original image API remains the player transport and Editor fallback.
        using (var request = UnityWebRequestTexture.GetTexture(url))
        {
            request.timeout = 45;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
                completed(DownloadHandlerTexture.GetContent(request));
            else
            {
                Debug.LogError("[PanelImage] Native download failed; HTTP=" + request.responseCode +
                    "; error=" + request.error + "; URL=" + url);
                completed(null);
            }
        }
    }
    private const string ENTITY_NAME = "Announcement";
    private const string ENTITY_GROUP = "Manager";

    public static AnnouncementData CachedData { get; private set; }
    public static Sprite CachedSprite { get; private set; }
    public static bool IsPreloaded { get; private set; }
    private static bool isLoading;
    private static int loadId;
    private static readonly List<Action> pendingCallbacks = new List<Action>();

    public static void PreloadAnnouncement(MonoBehaviour coroutineRunner, Action onComplete)
    {
        if (IsPreloaded && CachedData != null && (!CachedData.isActive || CachedSprite != null))
        {
            onComplete?.Invoke();
            return;
        }

        if (onComplete != null) pendingCallbacks.Add(onComplete);
        if (isLoading) return;
        isLoading = true;
        int id = ++loadId;
        RunDownload(LoadTimeout(id));
        FetchAnnouncementConfig(data =>
        {
            if (id != loadId || !isLoading) return;
            CachedData = data;

            if (data != null && data.isActive && !string.IsNullOrWhiteSpace(data.imageUrl))
            {
                RunDownload(DownloadImageCoroutine(data.imageUrl, id));
            }
            else
            {
                CompleteLoad();
            }
        });
    }

    private static IEnumerator LoadTimeout(int id)
    {
        // Includes config fetch plus the full image request budget.
        yield return new WaitForSecondsRealtime(90f);
        if (id != loadId || !isLoading) yield break;
        GameLog.LogWarning("[AnnouncementManager] Load timed out; menu can retry.");
        ++loadId;
        CompleteLoad();
    }

    private static void CompleteLoad()
    {
        isLoading = false;
        IsPreloaded = CachedData != null && (!CachedData.isActive || CachedSprite != null);
        var callbacks = pendingCallbacks.ToArray();
        pendingCallbacks.Clear();
        foreach (var callback in callbacks) callback();
    }

    private static IEnumerator DownloadImageCoroutine(string url, int id)
    {
        Texture2D texture = null;
        yield return DownloadPanelTexture(url, result => texture = result);
        if (id != loadId || !isLoading) { if (texture != null) Destroy(texture); yield break; }
        if (texture != null && texture.width > 0 && texture.height > 0)
            CachedSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        CompleteLoad();
    }

    public static void FetchAnnouncementConfig(Action<AnnouncementData> onConfigLoaded)
    {
        AnnouncementV2Catalog.Fetch(onConfigLoaded, () => FetchLegacyAnnouncementConfig(onConfigLoaded));
    }

    private static void FetchLegacyAnnouncementConfig(Action<AnnouncementData> onConfigLoaded)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[AnnouncementManager] Announcement Entity not found.");
            onConfigLoaded?.Invoke(null);
            return;
        }

        entity.Update(() =>
        {
            try
            {
                AnnouncementData data = new AnnouncementData
                {
                    isActive = entity["isPanelActive"].AsBool,
                    title = ReadPersianLString(entity, "windowTitle"),
                    subtitle = ReadPersianLString(entity, "Title"),
                    message = ReadPersianLString(entity, "Desc"),
                    buttonText = ReadPersianLString(entity, "btnText"),
                    imageUrl = entity["Image"].AsString,
                    buttonColor = entity["btnColor"].AsString,
                    buttonUrl = entity["btnUrl"].AsString,
                    isButtonActive = entity["isButtonActive"].AsBool
                };
                onConfigLoaded?.Invoke(data);
            }
            catch (Exception exception)
            {
                Debug.LogError("[AnnouncementManager] Error reading Properties: " + exception.Message);
                onConfigLoaded?.Invoke(null);
            }
        });
    }

    private static string ReadPersianLString(Entity entity, string propertyName)
    {
        string rawValue = entity[propertyName].AsString;
        if (string.IsNullOrWhiteSpace(rawValue)) return string.Empty;

        try
        {
            Dictionary<string, string> values = JsonConvert.DeserializeObject<Dictionary<string, string>>(rawValue);
            if (values != null && values.TryGetValue("Fa", out string persianText))
            {
                return persianText ?? string.Empty;
            }
            return string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogError($"[AnnouncementManager] Invalid LString in {propertyName}: {exception.Message}");
            return string.Empty;
        }
    }
}

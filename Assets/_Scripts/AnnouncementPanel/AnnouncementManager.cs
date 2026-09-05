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

public static class AnnouncementManager
{
    private const string ENTITY_NAME = "Announcement";
    private const string ENTITY_GROUP = "Manager";

    public static AnnouncementData CachedData { get; private set; }
    public static Sprite CachedSprite { get; private set; }
    public static bool IsPreloaded { get; private set; }

    public static void PreloadAnnouncement(MonoBehaviour coroutineRunner, Action onComplete)
    {
        if (IsPreloaded)
        {
            onComplete?.Invoke();
            return;
        }

        FetchAnnouncementConfig(data =>
        {
            CachedData = data;

            if (data != null && data.isActive && !string.IsNullOrWhiteSpace(data.imageUrl))
            {
                coroutineRunner.StartCoroutine(DownloadImageCoroutine(data.imageUrl, onComplete));
            }
            else
            {
                IsPreloaded = true;
                onComplete?.Invoke();
            }
        });
    }

    private static IEnumerator DownloadImageCoroutine(string url, Action onComplete)
    {
        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture != null && texture.width > 0 && texture.height > 0)
                {
                    CachedSprite = Sprite.Create(
                        texture,
                        new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f)
                    );
                }
            }
            else
            {
                Debug.LogError("[AnnouncementManager] Preload image failed: " + request.error);
            }

            IsPreloaded = true;
            onComplete?.Invoke();
        }
    }

    public static void FetchAnnouncementConfig(Action<AnnouncementData> onConfigLoaded)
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
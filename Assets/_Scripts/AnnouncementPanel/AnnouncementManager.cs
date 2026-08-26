using Newtonsoft.Json.Linq;
using System;
using Tetra;
using Tetra.Data;
using UnityEngine;

// کلاسی برای ساختاردهی اطلاعات دریافتی
public class AnnouncementData
{
    public bool isActive;
    public string title;
    public string subtitle; // <--- این خط برای دریافت تایتل دوم اضافه شد
    public string message;
    public string imageUrl;
}

public static class AnnouncementManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Announcement"; // نام انتیتی که در سرور ساختید

    public static void FetchAnnouncementConfig(Action<AnnouncementData> onConfigLoaded)
    {
        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        if (entity == null)
        {
            Debug.LogError("[AnnouncementManager] Entity not found.");
            onConfigLoaded?.Invoke(null);
            return;
        }

        entity.RPC("GetAnnouncementConfig", (Action<RPCCallBack>)((cb) =>
        {
            AnnouncementData data = null;

            if (cb.Success)
            {
                try
                {
                    JObject response = JObject.Parse(cb.Value);
                    if (response["Status"]?.ToString() == "Success")
                    {
                        // ساختار پارس کردن استرینگ که خودتان نوشته بودید حفظ شد
                        string jsonConfig = response["Config"]?.ToString();
                        if (!string.IsNullOrEmpty(jsonConfig))
                        {
                            data = Newtonsoft.Json.JsonConvert.DeserializeObject<AnnouncementData>(jsonConfig);
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[AnnouncementManager] Error parsing JSON: {e.Message}");
                }
            }
            else
            {
                Debug.LogError("[AnnouncementManager] RPC Connection Failed.");
            }

            onConfigLoaded?.Invoke(data);

        }), new FlexData());
    }
}
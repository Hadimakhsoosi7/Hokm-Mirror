using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;

public class ProfileSocialMedia : MonoBehaviour
{
    [Header("Social Media Icons (Parents)")]
    // این گیم‌ابجکت‌ها باید شامل خود دکمه آیکون و دکمه ادیت کنارش باشند
    public GameObject telegramObj;
    public GameObject instagramObj;
    public GameObject rubikaObj;

    [Header("Edit Buttons (Only for Owner)")]
    public GameObject btnEditTelegram;
    public GameObject btnEditInstagram;
    public GameObject btnEditRubika;

    [Header("Dynamic Edit Panel")]
    public GameObject editPanel;
    public TextMeshProUGUI txtEditTitle;
    public TMP_InputField inputFieldId;

    // دیتای فعلی کاربر
    private string currentTelegram, currentInstagram, currentRubika;
    private string editingPlatform; // مشخص می‌کند در حال ویرایش کدام شبکه هستیم

    public void SetupProfile(bool isMyProfile, string tgId, string instaId, string rubikaId)
    {
        currentTelegram = tgId;
        currentInstagram = instaId;
        currentRubika = rubikaId;

        // اگر پروفایل خودمونه، همه آیکون‌ها رو نشون بده (حتی اگر خالی باشن تا بتونه ادیت کنه)
        // اگر پروفایل بقیه است، فقط اونایی که پر هستن رو نشون بده
        telegramObj.SetActive(isMyProfile || !string.IsNullOrEmpty(tgId));
        instagramObj.SetActive(isMyProfile || !string.IsNullOrEmpty(instaId));
        rubikaObj.SetActive(isMyProfile || !string.IsNullOrEmpty(rubikaId));

        // دکمه‌های ادیت فقط برای پروفایل خودمون فعال می‌شن
        btnEditTelegram.SetActive(isMyProfile);
        btnEditInstagram.SetActive(isMyProfile);
        btnEditRubika.SetActive(isMyProfile);
    }

    // --- توابع باز کردن لینک‌ها (وصل شود به دکمه آیکون‌های اصلی) ---
    public void OpenTelegram()
    {
        if (!string.IsNullOrEmpty(currentTelegram))
            AnalyticsManager.Track("profile_action", new { schema_v = 2, action = "social_click", category = "telegram", result = "observed" });
        if (!string.IsNullOrEmpty(currentTelegram))
            Application.OpenURL("tg://resolve?domain=" + currentTelegram.Replace("@", ""));
    }

    public void OpenInstagram()
    {
        if (!string.IsNullOrEmpty(currentInstagram))
            AnalyticsManager.Track("profile_action", new { schema_v = 2, action = "social_click", category = "instagram", result = "observed" });
        if (!string.IsNullOrEmpty(currentInstagram))
            Application.OpenURL("instagram://user?username=" + currentInstagram.Replace("@", ""));
    }

    public void OpenRubika()
    {
        if (!string.IsNullOrEmpty(currentRubika))
            AnalyticsManager.Track("profile_action", new { schema_v = 2, action = "social_click", category = "rubika", result = "observed" });
        if (!string.IsNullOrEmpty(currentRubika))
            Application.OpenURL("https://rubika.ir/" + currentRubika.Replace("@", ""));
    }

    // --- توابع باز کردن پنل ویرایش (وصل شود به دکمه‌های ادیت کوچک) ---
    public void OnClickEditTelegram() => OpenEditPanel("Telegram", "آیدی تلگرام خود را وارد کنید", currentTelegram);
    public void OnClickEditInstagram() => OpenEditPanel("Instagram", "آیدی اینستاگرام خود را وارد کنید", currentInstagram);
    public void OnClickEditRubika() => OpenEditPanel("Rubika", "آیدی روبیکا خود را وارد کنید", currentRubika);

    private void OpenEditPanel(string platform, string titleText, string existingId)
    {
        editingPlatform = platform;
        txtEditTitle.text = titleText;
        inputFieldId.text = existingId;
        editPanel.SetActive(true);
    }

    public void SaveSocialId()
    {
        string newId = inputFieldId.text.Trim();

        // آپدیت متغیرهای لوکال برای رفرش سریع UI
        if (editingPlatform == "Telegram") currentTelegram = newId;
        else if (editingPlatform == "Instagram") currentInstagram = newId;
        else if (editingPlatform == "Rubika") currentRubika = newId;

        editPanel.SetActive(false);

        // گرفتن Entity مربوط به سوشال مدیا از منیجر
        Entity socialMediaEntity = TetraServer.EntityManager.GetEntity(ServerEntities.SocialMedia, ServerEntities.Manager);

        if (socialMediaEntity != null)
        {
            // فراخوانی RPC به سمت سرور با پاس دادن پلتفرم و آیدی
            socialMediaEntity.RPC("SetSocialMedia", (callback) =>
            {
                if (callback.Success)
                {
                    GameLog.Log($"[{editingPlatform}] ID successfully saved: {newId}");
                    // در صورت نیاز می‌توانید در اینجا UI را رفرش کنید یا پیام موفقیت نشان دهید
                }
                else
                {
                    Debug.LogError($"Failed to save {editingPlatform} ID. Error: {callback.Error}");
                    // در اینجا می‌توانید به کاربر پیام خطا نشان دهید
                }
            }, editingPlatform, newId); // ارسال پارامترها (objects)
        }
        else
        {
            Debug.LogError("SocialMedia Entity not found in Manager group!");
        }
    }
}

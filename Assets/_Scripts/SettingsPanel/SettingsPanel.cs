using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class SettingsPopup : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Change Name")]
    [SerializeField] private GameObject changeNamePanel;
    [SerializeField] private Button openChangeNameButton;
    [SerializeField] private Button closeChangeNameButton;
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button confirmButton;

    [Header("Success Message")]
    [SerializeField] private TMP_Text successMessageText;

    const int MIN_CHAR = 3;
    const int MAX_CHAR = 12;

    void Start()
    {
        panel.SetActive(false);
        changeNamePanel.SetActive(false);

        // محدودیت کاراکتر اینپوت فیلد
        nameInput.characterLimit = MAX_CHAR;
        
        // غیرفعال کردن دکمه تأیید در ابتدا
        confirmButton.interactable = false;

        // دکمه‌های باز و بسته شدن پنل اصلی
        openButton.onClick.AddListener(() => panel.SetActive(true));
        closeButton.onClick.AddListener(() => panel.SetActive(false));

        // دکمه‌های باز و بسته شدن پنل تغییر نام
        openChangeNameButton.onClick.AddListener(OpenChangeNamePanel);
        closeChangeNameButton.onClick.AddListener(() => changeNamePanel.SetActive(false));

        // دکمه تأیید تغییر نام
        confirmButton.onClick.AddListener(ChangeName);
        
        // چک کردن طول نام هنگام تایپ
        nameInput.onValueChanged.AddListener(OnNameInputChanged);
    }

    void OpenChangeNamePanel()
    {
        changeNamePanel.SetActive(true);
        nameInput.text = ProfileManager.Nickname;
        
        // آپدیت وضعیت دکمه بر اساس نام فعلی
        UpdateConfirmButton(nameInput.text.Trim());
    }

    void OnNameInputChanged(string input)
    {
        UpdateConfirmButton(input.Trim());
    }

    void UpdateConfirmButton(string name)
    {
        // دکمه فقط وقتی فعال بشه که نام حداقل ۳ کاراکتر باشه
        confirmButton.interactable = name.Length >= MIN_CHAR;
    }

    void ChangeName()
    {
        string newName = nameInput.text.Trim();
        
        if (newName.Length < MIN_CHAR || newName.Length > MAX_CHAR)
        {
            //Debug.LogWarning($"نام باید بین {MIN_CHAR} تا {MAX_CHAR} کاراکتر باشد!");
            return;
        }

        ProfileManager.SetNickname(newName);
        
        // بستن پنل تغییر نام
        changeNamePanel.SetActive(false);
        nameInput.text = "";
        
        StartCoroutine(ShowSuccessMessage());
    }

    IEnumerator ShowSuccessMessage()
    {
        successMessageText.text = ".نام شما با موفقیت تغییر یافت";
        successMessageText.gameObject.SetActive(true);
        
        yield return new WaitForSeconds(1.5f);
        
        // محو شدن تدریجی
        float fadeTime = 0.5f;
        float elapsed = 0f;
        Color color = successMessageText.color;
        
        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            color.a = Mathf.Lerp(1, 0, elapsed / fadeTime);
            successMessageText.color = color;
            yield return null;
        }
        
        successMessageText.gameObject.SetActive(false);
        color.a = 1;
        successMessageText.color = color;
    }

    void OnDestroy()
    {
        nameInput.onValueChanged.RemoveListener(OnNameInputChanged);
    }
}
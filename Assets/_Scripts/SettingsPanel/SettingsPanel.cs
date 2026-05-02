using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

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
    [SerializeField] private TMP_Text confirmButtonText;

    [Header("Success Message")]
    [SerializeField] private TMP_Text successMessageText;

    const int MIN_CHAR = 3;
    const int MAX_CHAR = 12;
    const string ENTITY_GROUP = "Manager";
    const string ENTITY_NAME = "Economy";

    private bool isFirstTimeFree;

    void Start()
    {
        panel.SetActive(false);
        changeNamePanel.SetActive(false);

        nameInput.characterLimit = MAX_CHAR;
        confirmButton.interactable = false;

        openButton.onClick.AddListener(() => panel.SetActive(true));
        closeButton.onClick.AddListener(() => panel.SetActive(false));
        openChangeNameButton.onClick.AddListener(OpenChangeNamePanel);
        closeChangeNameButton.onClick.AddListener(() => changeNamePanel.SetActive(false));
        confirmButton.onClick.AddListener(ChangeName);
        nameInput.onValueChanged.AddListener(OnNameInputChanged);
    }

    void OpenChangeNamePanel()
    {
        changeNamePanel.SetActive(true);
        nameInput.text = ProfileManager.Nickname;
        
        isFirstTimeFree = !TetraServer.ClientFlexData["Meta"]["HasChangedName"].asBoolDef(false);
        
        if (confirmButtonText != null)
            confirmButtonText.text = isFirstTimeFree ? "تایید (رایگان 🎁)" : "تایید (۱۰۰۰ سکه 💰)";
        
        UpdateConfirmButton(nameInput.text.Trim());
    }

    void OnNameInputChanged(string input)
    {
        UpdateConfirmButton(input.Trim());
    }

    void UpdateConfirmButton(string name)
    {
        bool validLength = name.Length >= MIN_CHAR;
        bool notSameName = name != ProfileManager.Nickname;
        
        if (!validLength || !notSameName)
        {
            confirmButton.interactable = false;
            return;
        }
        
        // اگه رایگان نیست و سکه کافی نداره
        if (!isFirstTimeFree && CurrencyManager.Coin < 1000)
        {
            confirmButton.interactable = false;
            return;
        }
        
        confirmButton.interactable = true;
    }

    void ChangeName()
    {
        string newName = nameInput.text.Trim();
        
        if (newName.Length < MIN_CHAR || newName.Length > MAX_CHAR)
            return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
        
        entity.RPC("ChangeName", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                ProfileManager.SetNickname(newName);
                CurrencyManager.Refresh();
                
                changeNamePanel.SetActive(false);
                nameInput.text = "";
                
                StartCoroutine(ShowSuccessMessage());
            }
        });
    }

    IEnumerator ShowSuccessMessage()
    {
        successMessageText.text = ".نام شما با موفقیت تغییر یافت";
        successMessageText.gameObject.SetActive(true);
        
        yield return new WaitForSeconds(1.5f);
        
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
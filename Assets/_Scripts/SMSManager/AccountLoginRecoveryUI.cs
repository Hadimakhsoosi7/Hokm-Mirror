using System;
using System.Collections;
using System.Collections.Generic;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Behaviour only. All visuals and static copy are authored in PhoneAccountUI prefabs.</summary>
public sealed class AccountLoginRecoveryUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static bool IsSwitchingAccount { get; private set; }
    private static AccountLoginRecoveryUI instance;
    private static PhoneAccountUIRoot theme;
    private enum Page { Choice, RegisterIntro, Intro, Waiting, Accounts, Confirm, UnlinkConfirm, Unlinking, UnlinkDone, UnlinkError, Error, Switching }
    private Page page;
    private AccountRecoveryClient client;
    private PhoneAccountUIRoot ui;
    private PhoneAccountPanelView current;
    private AccountRecoveryUI registration;
    private List<AccountRecoveryClient.Account> accounts;
    private AccountRecoveryClient.Account selected;
    private float retryAt, unlinkDeadline;
    private readonly Dictionary<PhoneAccountPanelView, string> authoredMessages = new Dictionary<PhoneAccountPanelView, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null; theme = null;
        IsOpen = IsSwitchingAccount = false;
        SceneManager.sceneLoaded -= SceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += SceneLoaded;
        SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "LoginScene") IsSwitchingAccount = false;
        if (scene.name != "Menu" || (instance != null && instance.gameObject.scene == scene)) return;
        instance = new GameObject("PhoneAccountController").AddComponent<AccountLoginRecoveryUI>();
    }

    private IEnumerator Start()
    {
        yield return null;
        Canvas canvas = null;
        foreach (var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.isRootCanvas && candidate.gameObject.scene == gameObject.scene)
            { canvas = candidate; if (candidate.name == "Canvas") break; }
        if (canvas == null || Theme == null) { Debug.LogError("Assign the PhoneAccountUI prefab and scene Canvas."); yield break; }
        client = gameObject.AddComponent<AccountRecoveryClient>();
        client.StatusChanged += SetBody;
        client.Failed += ShowError;
        client.AccountsReceived += ShowAccounts;
        PhoneAccountUIRoot sceneView = null;
        foreach (var candidate in FindObjectsByType<PhoneAccountUIRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.gameObject.scene == gameObject.scene) { sceneView = candidate; break; }
        BindView(sceneView != null ? sceneView : Instantiate(Theme, canvas.transform, false));
        registration = FindFirstObjectByType<AccountRecoveryUI>(FindObjectsInactive.Include);
        if (registration != null) registration.SetRegistrationView(ui.FindPage("RegisterWaiting"));
    }

    private void BindView(PhoneAccountUIRoot root)
    {
        ui = root;
        foreach (var panel in ui.Panels)
        {
            authoredMessages[panel] = PhoneAccountPanelView.AuthoredText(panel.Message);
            panel.gameObject.SetActive(false);
            if (panel.PageId == "RegisterWaiting") continue;
            if (panel.Primary != null) panel.Primary.onClick.AddListener(OnPrimary);
            if (panel.Secondary != null) panel.Secondary.onClick.AddListener(OnSecondary);
            if (panel.Close != null) panel.Close.onClick.AddListener(Close);
        }
        ui.gameObject.SetActive(true);
    }

    private static PhoneAccountUIRoot Theme => instance != null && instance.ui != null ? instance.ui :
        (theme != null ? theme : (theme = Resources.Load<PhoneAccountUIRoot>("PhoneAccountUI")));
    public static string ResolveText(string key) => Theme != null && Theme.Texts != null ? Theme.Texts.Resolve(key) : key;

    public static void ApplyFont(TMP_Text text, bool numeric)
    {
        if (text == null || Theme == null) return;
        text.font = numeric ? Theme.NumberFont : Theme.TextFont;
        text.fontSharedMaterial = text.font.material;
    }

    public static bool OpenSettings(AccountRecoveryUI source)
    {
        if (instance == null || instance.ui == null || IsSwitchingAccount) return false;
        instance.registration = source;
        instance.client.Cancel();
        IsOpen = true;
        if (source.IsPhoneBound) instance.ShowUnlinkConfirmation();
        else instance.ShowChoice();
        return true;
    }

    private void ShowPage(Page next, string dynamicMessage = null)
    {
        if (current != null) current.gameObject.SetActive(false);
        page = next;
        current = ui.FindPage(next.ToString());
        if (current == null) { Debug.LogError("Missing phone-account page: " + next); return; }
        if (current.Message != null)
            current.Message.text = dynamicMessage == null ? authoredMessages[current] :
                (string.IsNullOrEmpty(current.DynamicMessageTemplate) ? ResolveText(dynamicMessage) :
                    current.DynamicMessageTemplate.Replace("{message}", ResolveText(dynamicMessage)));
        if (current.Primary != null) current.Primary.interactable = true;
        if (current.Close != null) current.Close.interactable = true;
        AutoPanelAnimator.OpenPopup(current.gameObject);
    }

    private void ShowChoice() => ShowPage(Page.Choice);

    private void ShowUnlinkConfirmation()
    {
        ShowPage(Page.UnlinkConfirm);
        if (current.Value != null) current.Value.text = registration != null ? registration.BoundPhoneNumber : "";
    }

    private void OnSecondary()
    {
        if (page == Page.Choice) Open();
        else if (page == Page.Confirm) ShowAccounts(accounts);
        else if (page == Page.UnlinkConfirm || page == Page.UnlinkError) Close();
        else ShowChoice();
    }

    public void Open()
    {
        if (ui == null || IsSwitchingAccount) return;
        if (PhoneRecoveryBridge.IsRecoveryActive && registration != null) registration.CancelRegistration();
        IsOpen = true;
        client.Cancel(); selected = null; accounts = null;
        ShowPage(Page.Intro);
    }

    private void OnPrimary()
    {
        if (page == Page.Switching || page == Page.Unlinking) return;
        if (page == Page.UnlinkConfirm || page == Page.UnlinkError) { UnlinkPhone(); return; }
        if (page == Page.UnlinkDone) { Close(); return; }
        if (page == Page.Choice) { ShowPage(Page.RegisterIntro); return; }
        if (page == Page.RegisterIntro)
        {
            Close();
            if (registration != null) registration.OpenRegistration();
            return;
        }
        if (page == Page.Confirm) { ConfirmAccount(); return; }
        if (page == Page.Waiting && Time.realtimeSinceStartup < retryAt) return;
        BeginRecovery();
    }

    private void BeginRecovery()
    {
        if (Application.internetReachability == NetworkReachability.NotReachable)
        { ShowError("به اینترنت متصل نیستی. اتصال را بررسی کن و دوباره تلاش کن."); return; }
        selected = null; accounts = null;
        ShowPage(Page.Waiting);
        retryAt = Time.realtimeSinceStartup + 60f;
        current.Primary.interactable = false;
        client.Begin();
    }

    private void UnlinkPhone()
    {
        if (registration == null || registration.recoveryBridge == null) return;
        ShowPage(Page.Unlinking);
        current.Primary.interactable = current.Close.interactable = false;
        unlinkDeadline = Time.realtimeSinceStartup + 15f;
        registration.recoveryBridge.UnBindAccount(success =>
        {
            if (this == null || page != Page.Unlinking) return;
            ShowPage(success ? Page.UnlinkDone : Page.UnlinkError);
        });
    }

    private void Update()
    {
        if (!IsOpen || current == null) return;
        if (page == Page.Waiting)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(retryAt - Time.realtimeSinceStartup));
            if (current.Value != null) current.Value.text = TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss");
            current.Primary.interactable = seconds == 0;
        }
        if (page == Page.Unlinking && Time.realtimeSinceStartup >= unlinkDeadline)
            ShowPage(Page.UnlinkError, "وضعیت اتصال را بررسی کن و دوباره تلاش کن.");
        if ((page == Page.Accounts || page == Page.Confirm) && !client.HasValidSession)
            ShowError("مهلت انتخاب حساب تمام شد. دوباره شماره‌ات را تایید کن.");
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void ShowAccounts(List<AccountRecoveryClient.Account> found)
    {
        accounts = found;
        if (found == null || found.Count == 0)
        {
            ShowError("حسابی با این شماره پیدا نشد. مطمئن شو پیامک را با همان شماره‌ای که قبلاً ثبت کردی فرستاده‌ای.");
            return;
        }
        ShowPage(Page.Accounts);
        for (int i = current.AccountsContent.childCount - 1; i >= 0; i--)
        {
            var child = current.AccountsContent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        foreach (var account in found)
        {
            var row = Instantiate(current.AccountRowPrefab, current.AccountsContent, false);
            row.SetData(account.Name, account.UniqueId, account.Level, account.Trophy, account.Id == TetraServer.AccountId);
            row.SelectButton.onClick.AddListener(() => SelectAccount(account));
            row.gameObject.SetActive(true);
        }
        StartCoroutine(ScrollToTopAfterLayout(current));
    }

    private IEnumerator ScrollToTopAfterLayout(PhoneAccountPanelView panel)
    {
        yield return null;
        if (panel == null || current != panel) yield break;
        Canvas.ForceUpdateCanvases();
        panel.AccountsScroll.StopMovement();
        panel.AccountsScroll.verticalNormalizedPosition = 1f;
    }

    private void SelectAccount(AccountRecoveryClient.Account account)
    {
        selected = account;
        bool saved = registration != null ? registration.IsPhoneBound : ChatPhoneAccess.HasVerifiedPhone;
        ShowPage(Page.Confirm);
        string template = current.DynamicMessageTemplate;
        current.Message.text = template.Replace("{name}", account.Name).Replace("{id}", account.UniqueId)
            .Replace("{warning}", saved ? "" : ResolveText("UnsavedAccountWarning"));
    }

    private void ConfirmAccount()
    {
        if (!client.TryGetLoginToken(selected, out string token))
        { ShowError("مهلت بازیابی تمام شد. دوباره شماره‌ات را تایید کن."); return; }
        ShowPage(Page.Switching);
        current.Primary.interactable = current.Close.interactable = false;
        IsSwitchingAccount = true;
        TetraServer.Disconnect(true);
        TetraServer.LoginToken = token;
        TetraServer.HasGameSession = false;
        PlayerPrefs.DeleteKey("LastActiveTime");
        PlayerPrefs.DeleteKey("LastSessionIdHash");
        PlayerPrefs.Save();
        client.Cancel();
        SceneManager.LoadScene("LoginScene");
    }

    private void ShowError(string message)
    {
        ShowPage(Page.Error, message);
    }

    private void SetBody(string message)
    {
        if (current != null && current.Message != null) current.Message.text = ResolveText(message);
    }

    private void Close()
    {
        if (IsSwitchingAccount || page == Page.Unlinking) return;
        client.Cancel(); IsOpen = false;
        if (current != null) AutoPanelAnimator.ClosePopup(current.gameObject);
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        IsOpen = false; instance = null;
    }
}

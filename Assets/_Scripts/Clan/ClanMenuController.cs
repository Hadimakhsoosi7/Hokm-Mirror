using System;
using TMPro;
using UnityEngine;
using System.Threading;

namespace Hokm.Clans
{
    [DisallowMultipleComponent]
    public sealed class ClanMenuController : MonoBehaviour
    {
        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private FooterMenu footer;
        [SerializeField] private ClanMenuView view;
        [SerializeField] private RectTransform overlayPanelsRoot;
        [SerializeField] private GameObject voicePremiumPurchasePanel;
        [SerializeField] private ComingSoonController createLevelNotice;
        [SerializeField] private TMP_FontAsset placeholderFont;
        [SerializeField] private GameObject unreadBadge;
        [SerializeField] private TMP_Text unreadCountText;
        [SerializeField, Min(10)] private float memberRefreshSeconds = 30;
        private ClanService service;
        private ClanKeyboardLayout keyboardLayout;
        private float nextRefresh;
        private bool suggestionsLoaded;
        private float nextAccessRefresh;
        private bool accessRefreshing;
        private string accessAccount;
        private readonly CancellationTokenSource accessLifetime = new CancellationTokenSource();

        private async void RefreshAccess()
        {
            if (accessRefreshing) return;
            accessRefreshing = true;
            try
            {
                await ClanAccessClient.Refresh(accessLifetime.Token);
                if (this != null && view != null) view.SetAllianceAccess(ClanAccessClient.Allowed, ClanAccessClient.Message);
            }
            finally { accessRefreshing = false; }
        }
        public ClanService Service => service;
        public ClanMenuView View => view;

        private void Awake()
        {
            if (service != null) return;
            service = new ClanService(new TetraClanGateway(), new PlayerPrefsClanReadStore());
            service.Changed += RefreshBadge;
            service.OperationSucceeded += ScheduleRefresh;
        }
        private void Start()
        {
            if (service == null) Awake();
            UMI.MobileInput.Init();
            if (contentRoot == null && footer != null) contentRoot = footer.clanPanel;
            if (contentRoot == null)
            { Debug.LogError("Clan: assign the rightmost footer panel as Content Root.", this); enabled = false; return; }
            if (view == null) view = contentRoot.GetComponentInChildren<ClanMenuView>(true);
            if (view == null)
            {
                var prefab = Resources.Load<GameObject>("HokmClanDesigned") ?? Resources.Load<GameObject>("HokmClanPlaceholder");
                view = prefab != null ? Instantiate(prefab, contentRoot, false).GetComponent<ClanMenuView>()
                    : ClanPlaceholderBuilder.Build(contentRoot, placeholderFont);
            }
            view.gameObject.SetActive(true);
            view.AttachOverlayPanels(overlayPanelsRoot);
            view.Bind(service, voicePremiumPurchasePanel, createLevelNotice);
            ClanAccessClient.Reset();
            view.SetAllianceAccess(false, ClanAccessClient.Message);
            view.GameInviteRequested += JoinGame;
            view.ProfileRequested += OpenProfile;
            view.ClanInviteRequested += CopyClanInvite;
            keyboardLayout = new ClanKeyboardLayout(view, footer != null ? footer.footerContainer : null);
            if (unreadBadge == null && footer != null && footer.clanBackground.image != null)
            {
                var badge = ClanPlaceholderBuilder.Rect("ClanUnreadBadge", footer.clanBackground.image.transform);
                badge.anchorMin = badge.anchorMax = new Vector2(.9f, .85f);
                badge.sizeDelta = new Vector2(22, 22);
                var image = badge.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.color = new Color(.95f, .25f, .23f); image.raycastTarget = false;
                unreadBadge = badge.gameObject;
            }
            if (unreadCountText == null && unreadBadge != null)
                unreadCountText = unreadBadge.GetComponentInChildren<TMP_Text>(true);
            RefreshBadge();
        }
        private void Update()
        {
            if (service == null || view == null) return;
            if (accessAccount != service.AccountId)
            {
                accessAccount = service.AccountId;
                ClanAccessClient.Reset();
                view.SetAllianceAccess(false, ClanAccessClient.Message);
                nextAccessRefresh = 0;
            }
            if (!service.Online)
            {
                view.SetAllianceAccess(false, "برای استفاده از بخش اتحاد به سرور متصل شوید.");
                nextAccessRefresh = 0;
            }
            else if (Time.unscaledTime >= nextAccessRefresh && !accessRefreshing)
            {
                nextAccessRefresh = Time.unscaledTime + 15;
                RefreshAccess();
            }
            service.Tick(DateTime.UtcNow);
            if (!service.Online) suggestionsLoaded = false;
            if (service.Online && ClanAccessClient.Allowed && !service.Busy && !suggestionsLoaded)
            { suggestionsLoaded = true; _ = service.Search("", 1); }
            bool tabVisible = footer != null && footer.CurrentTab == 4 && view.isActiveAndEnabled;
            view.SetForeground(tabVisible);
            keyboardLayout?.Update(tabVisible && view.ChatVisible);
            service.SetVisible(tabVisible && view.ChatVisible);
            if (tabVisible && ClanAccessClient.Allowed && service.Online && service.Snapshot.Exists && !service.Busy && Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + Mathf.Max(10, memberRefreshSeconds);
                _ = service.RefreshDetails();
            }
        }
        private void RefreshBadge()
        {
            int count = service != null ? service.UnreadCount : 0;
            if (unreadCountText != null)
                unreadCountText.text = count > 99 ? "99+" : count.ToString();
            if (unreadBadge != null) unreadBadge.SetActive(count > 0);
        }
        private void ScheduleRefresh(ClanOperation operation)
        { if (operation != ClanOperation.ReportClan && operation != ClanOperation.ReportMessage && operation != ClanOperation.DeleteMessage) nextRefresh = 0; }
        private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
        private void JoinGame(string code)
        {
            if (FriendlyMatchUIManager.Instance != null) FriendlyMatchUIManager.Instance.JoinFromInvite(code);
            else view.ShowNotice("بخش بازی دوستانه هنوز آماده نیست.");
        }
        private void OpenProfile(string accountId)
        {
            if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.OpenProfileFromNetwork(accountId);
            else view.ShowNotice("بخش پروفایل هنوز آماده نیست.");
        }
        private void CopyClanInvite(string tag)
        {
            GUIUtility.systemCopyBuffer = RTLLocalizationStudio.SourceTextIndex.Translate("به اتحاد ما در حکم بپیوند: #" + tag);
            view.ShowNotice("متن دعوت و شناسهٔ اتحاد کپی شد.");
        }
        private void OnDisable() { service?.SetVisible(false); }
        private void OnDestroy()
        {
            accessLifetime.Cancel();
            accessLifetime.Dispose();
            if (view != null)
            {
                view.GameInviteRequested -= JoinGame; view.ProfileRequested -= OpenProfile;
                view.ClanInviteRequested -= CopyClanInvite; view.Unbind();
            }
            keyboardLayout?.Dispose();
            if (service != null) { service.Changed -= RefreshBadge; service.OperationSucceeded -= ScheduleRefresh; service.Dispose(); service = null; }
        }
    }
}

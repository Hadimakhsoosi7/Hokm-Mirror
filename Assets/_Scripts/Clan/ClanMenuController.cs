using System;
using TMPro;
using UnityEngine;

namespace Hokm.Clans
{
    [DisallowMultipleComponent]
    public sealed class ClanMenuController : MonoBehaviour
    {
        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private FooterMenu footer;
        [SerializeField] private ClanMenuView view;
        [SerializeField] private TMP_FontAsset placeholderFont;
        [SerializeField] private GameObject unreadBadge;
        [SerializeField, Min(10)] private float memberRefreshSeconds = 30;
        private ClanService service;
        private ClanKeyboardLayout keyboardLayout;
        private float nextRefresh;
        public ClanService Service => service;
        public ClanMenuView View => view;

        private void Awake()
        {
            service = new ClanService(new TetraClanGateway(), new PlayerPrefsClanReadStore());
            service.Changed += RefreshBadge;
            service.OperationSucceeded += ScheduleRefresh;
        }
        private void Start()
        {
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
            view.Bind(service);
            view.GameInviteRequested += JoinGame;
            view.ShareGameInviteRequested += ShareGame;
            view.ProfileRequested += OpenProfile;
            view.ClanInviteRequested += CopyClanInvite;
            keyboardLayout = new ClanKeyboardLayout((RectTransform)view.transform,
                FindFirstObjectByType<AZKit.MobileKeyboardRaiser.KeyboardHeightDetector>());
            if (unreadBadge == null && footer != null && footer.clanBackground.image != null)
            {
                var badge = ClanPlaceholderBuilder.Rect("ClanUnreadBadge", footer.clanBackground.image.transform);
                badge.anchorMin = badge.anchorMax = new Vector2(.9f, .85f);
                badge.sizeDelta = new Vector2(22, 22);
                var image = badge.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.color = new Color(.95f, .25f, .23f); image.raycastTarget = false;
                unreadBadge = badge.gameObject;
            }
            RefreshBadge();
        }
        private void Update()
        {
            if (service == null || view == null) return;
            service.Tick(DateTime.UtcNow);
            bool tabVisible = footer != null && footer.CurrentTab == 4 && view.isActiveAndEnabled;
            view.SetForeground(tabVisible);
            keyboardLayout?.Update(tabVisible);
            service.SetVisible(tabVisible && view.ChatVisible);
            if (tabVisible && service.Online && service.Snapshot.Exists && !service.Busy && Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + Mathf.Max(10, memberRefreshSeconds);
                _ = service.RefreshDetails();
            }
        }
        private void RefreshBadge()
        { if (unreadBadge != null) unreadBadge.SetActive(service != null && service.UnreadCount > 0); }
        private void ScheduleRefresh(ClanOperation operation)
        { if (operation != ClanOperation.ReportClan && operation != ClanOperation.ReportMessage && operation != ClanOperation.DeleteMessage) nextRefresh = 0; }
        private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
        private void JoinGame(string code)
        {
            if (FriendlyMatchUIManager.Instance != null) FriendlyMatchUIManager.Instance.JoinFromInvite(code);
            else view.ShowNotice("بخش بازی دوستانه هنوز آماده نیست.");
        }
        private void ShareGame()
        {
            var friendly = FriendlyMatchUIManager.Instance;
            string code = friendly != null && friendly.roomCodeDisplay != null ? friendly.roomCodeDisplay.text.Trim() : "";
            if (string.IsNullOrEmpty(code)) { view.ShowNotice("برای دعوت، ابتدا یک میز دوستانه بسازید."); return; }
            service.Send("[INVITE]:" + code);
        }
        private void OpenProfile(string accountId)
        {
            if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.OpenProfileFromNetwork(accountId);
            else view.ShowNotice("بخش پروفایل هنوز آماده نیست.");
        }
        private void CopyClanInvite(string tag)
        {
            GUIUtility.systemCopyBuffer = "به کلن ما در حکم بپیوند: #" + tag;
            view.ShowNotice("متن دعوت و شناسهٔ کلن کپی شد.");
        }
        private void OnDisable() { service?.SetVisible(false); }
        private void OnDestroy()
        {
            if (view != null)
            { view.GameInviteRequested -= JoinGame; view.ShareGameInviteRequested -= ShareGame;
                view.ProfileRequested -= OpenProfile; view.ClanInviteRequested -= CopyClanInvite; view.Unbind(); }
            keyboardLayout?.Dispose();
            if (service != null) { service.Changed -= RefreshBadge; service.OperationSucceeded -= ScheduleRefresh; service.Dispose(); service = null; }
        }
    }
}

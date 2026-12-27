public static partial class ThrowableChecks
{
    private static void CheckGiftPanel()
    {
        var host = new UnityEngine.GameObject();
        var view = host.AddComponent<ThrowablePanelView>();
        view.scrollRect = new UnityEngine.GameObject().AddComponent<UnityEngine.UI.ScrollRect>();
        view.scrollRect.viewport = new UnityEngine.GameObject().transform;
        view.scrollRect.viewport.rect = new UnityEngine.Rect { width = 640, height = 525 };
        view.content = new UnityEngine.GameObject().transform;
        view.unlockedGrid = new UnityEngine.GameObject().AddComponent<UnityEngine.UI.GridLayoutGroup>();
        view.lockedGrid = new UnityEngine.GameObject().AddComponent<UnityEngine.UI.GridLayoutGroup>();
        view.lockedHeader = new UnityEngine.GameObject().transform;
        view.notificationPopup = new UnityEngine.GameObject();
        view.RefreshSections(7, 10, true);
        Check(view.unlockedGrid.constraintCount == 4 && view.lockedGrid.constraintCount == 4 &&
            view.unlockedGrid.cellSize.y * 3 + view.unlockedGrid.spacing.y * 2 <= 525.01f,
            "Gift viewport fits three rows and each section uses four columns");
        Check(view.lockedHeader.gameObject.activeSelf && view.lockedGrid.gameObject.activeSelf &&
            -view.lockedHeader.anchoredPosition.y >= view.unlockedGrid.transform.gameObject.transform.rect.height &&
            -view.lockedGrid.transform.gameObject.transform.anchoredPosition.y > -view.lockedHeader.anchoredPosition.y &&
            view.content.rect.height > view.scrollRect.viewport.rect.height,
            "Locked header and items follow unlocked items in one scrollable content");
        Check(view.scrollRect.verticalNormalizedPosition == 1, "A newly opened gift panel starts at the top");
        view.scrollRect.verticalNormalizedPosition = .35f;
        view.RefreshSections(7, 10, false);
        Check(view.scrollRect.verticalNormalizedPosition == .35f, "Busy/catalog refresh retains the current scroll position");
        view.RefreshSections(17, 0, false);
        Check(!view.lockedHeader.gameObject.activeSelf && !view.lockedGrid.gameObject.activeSelf &&
            view.content.rect.height > 525, "All-unlocked catalogs scroll without an empty locked section");
        view.RefreshSections(0, 10, false);
        Check(!view.unlockedGrid.gameObject.activeSelf && view.lockedHeader.anchoredPosition.y == 0 &&
            view.lockedGrid.gameObject.activeSelf, "All-locked catalog starts with its divider without an empty leading grid");
        view.scrollRect.viewport.rect = new UnityEngine.Rect { width = 320, height = 262.5f };
        view.RefreshSections(7, 10, false);
        Check(view.unlockedGrid.cellSize.x * 4 + view.unlockedGrid.spacing.x * 3 <= 320.01f &&
            view.unlockedGrid.cellSize.y * 3 + view.unlockedGrid.spacing.y * 2 <= 262.51f,
            "Four-by-three layout remains inside a smaller viewport");

        var panel = host.AddComponent<ThrowablePanelUI>();
        panel.panelContainer = host;
        panel.notificationText = new UnityEngine.GameObject().AddComponent<RTLTMPro.RTLTextMeshPro>();
        panel.notificationGroup = panel.notificationText.gameObject.AddComponent<UnityEngine.CanvasGroup>();
        var offer = new ThrowableNetworkManager.Offer { available = true, unlocked = false, palaceItemId = 12, requiredLevel = 3 };
        SetField(panel, "offers", new System.Collections.Generic.Dictionary<string, ThrowableNetworkManager.Offer> { ["EsfandSmoke"] = offer });
        var select = typeof(ThrowablePanelUI).GetMethod("OnItemSelected", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        select.Invoke(panel, new object[] { "EsfandSmoke", 1, null });
        Check(view.notificationPopup.activeSelf &&
            panel.notificationText.text == "برای استفاده از این پک، ابتدا کارت قصر خود را به لول 3 برسانید." && panel.Coroutines.Count == 0,
            "Locked-item click opens a persistent modal with the server requirement and no auto-hide timer");
        offer.requiredLevel = 5;
        select.Invoke(panel, new object[] { "EsfandSmoke", 1, null });
        Check(view.notificationPopup.activeSelf &&
            panel.notificationText.text == "برای استفاده از این پک، ابتدا کارت قصر خود را به لول 5 برسانید." && panel.Coroutines.Count == 0,
            "Repeated locked selection replaces the modal text with the latest required level");
        panel.ClosePanel();
        Check(!view.notificationPopup.activeSelf && !host.activeSelf,
            "Closing the gift panel also closes the locked-item modal");
    }
}

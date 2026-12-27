using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class ThrowableChecks
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
    public static Dictionary<string, int[]> Rules() => Rules(new EntityCode());
    private static Dictionary<string, int[]> Rules(EntityCode code) =>
        (Dictionary<string, int[]>)typeof(EntityCode).GetField("throwableRules", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(code);
    private static User NewUser(int coins = 1000)
    {
        var user = new User();
        user.ClientFlexData["Resource"]["Coin"].asInt = coins;
        user.ClientFlexData["Resource"]["Cash"].asInt = 100;
        UserManager.Users[user.Id] = user;
        return user;
    }
    private static FlexData Request(string item, string id = null, int target = 1)
    {
        var request = new FlexData();
        request["ItemId"].asString = item;
        request["TargetSeatIndex"].asInt = 1;
        request["TargetPlayerIndex"].asInt = target;
        request["SessionId"].asString = "session";
        request["RequestId"].asString = id ?? Guid.NewGuid().ToString("N");
        if (item == "HafezFortune") request["ContentId"].asString = "hafez-001";
        return request;
    }
    private static JObject Buy(EntityCode code, User user, FlexData request)
    {
        var response = new RPCResponse();
        code.ThrowItemRequest(response, user, request);
        return response.Last;
    }
    private static bool Success(JObject response) => (string)response["Status"] == "Success";
    private static void SetItem(User user, int id, bool owned, int level) =>
        user.Items[id.ToString()] = new JObject { ["Owned"] = owned, ["Level"] = level };
    private static JObject Catalog(EntityCode code, User user)
    {
        var response = new RPCResponse();
        code.GetThrowablePrices(response, user, new FlexData());
        return response.Last;
    }
    private static bool Verify(EntityCode code, User owner, string id, string item = "Tea", string session = "session", int target = 1)
    {
        var request = new FlexData();
        request["SenderAccountId"].asString = owner.Id;
        request["ReceiptId"].asString = id;
        request["SessionId"].asString = session;
        request["ItemId"].asString = item;
        request["TargetPlayerIndex"].asInt = target;
        var response = new RPCResponse();
        code.VerifyThrowable(response, NewUser(), request);
        return Success(response.Last);
    }
    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

    public static void Run()
    {
        var code = new EntityCode();
        var thresholds = new Dictionary<string, int>
        {
            ["Tea"] = 5, ["GoldRain"] = 8, ["Gramophone"] = 7, ["Cactus"] = 3,
            ["AlarmClock"] = 6, ["VelvetCushion"] = 4, ["EsfandSmoke"] = 9,
            ["GoldenLion"] = 10, ["RedCarpet"] = 5, ["HafezFortune"] = 6
        };
        foreach (var entry in Rules(code).Where(pair => pair.Value[2] > 0))
        {
            var user = NewUser();
            int palaceId = entry.Value[2];
            int minimum = thresholds[entry.Key];
            Check(entry.Value[0] == 150 && entry.Value[3] == minimum, "Requested palace price and level: " + entry.Key);
            Check(!Success(Buy(code, user, Request(entry.Key))), entry.Key + " must require ownership");
            SetItem(user, palaceId, false, minimum);
            Check(!Success(Buy(code, user, Request(entry.Key))), "Unowned level must not unlock");
            SetItem(user, palaceId, true, minimum - 1);
            Check(!(bool)Catalog(code, user)["Availability"][entry.Key]["Unlocked"], "Catalog below level");
            Check(!Success(Buy(code, user, Request(entry.Key))), "Server must reject below level independently of catalog");
            Check(user.ClientFlexData["Resource"]["Coin"].asInt == 1000, "Rejected throws must not charge");
            SetItem(user, palaceId, true, minimum);
            Check((bool)Catalog(code, user)["Availability"][entry.Key]["Unlocked"], "Catalog at threshold");
            var request = Request(entry.Key);
            Check(Success(Buy(code, user, request)), "Owned threshold must unlock " + entry.Key);
            Check(user.ClientFlexData["Resource"]["Coin"].asInt == 850, "Exactly one payment");
            Check(Success(Buy(code, user, request)) && user.ClientFlexData["Resource"]["Coin"].asInt == 850, "Retry must not charge twice");
            var mismatch = Request(entry.Key, request["RequestId"].asString, 2);
            Check(!Success(Buy(code, user, mismatch)), "Receipt cannot be rebound to another target");
        }

        var poor = NewUser(149);
        SetItem(poor, 14, true, thresholds["Tea"]);
        Check(!Success(Buy(code, poor, Request("Tea"))) && poor.ClientFlexData["Resource"]["Coin"].asInt == 149, "Insufficient coins");
        var outage = NewUser();
        outage.PalaceAvailable = false;
        var unavailable = Catalog(code, outage);
        Check(!(bool)unavailable["Availability"]["Tea"]["Available"] && (bool)unavailable["Availability"]["Tomato"]["Unlocked"], "Palace dependency outage must fail closed locally");
        Check(!Success(Buy(code, outage, Request("Tea"))) && Success(Buy(code, outage, Request("Tomato"))), "Outage must not block public gifts");
        var gated = NewUser(); SetItem(gated, 14, true, thresholds["Tea"]); gated.HasPalaceAccess = false;
        Check(!Success(Buy(code, gated, Request("Tea"))), "Palace release gate must be respected");
        gated.HasPalaceAccess = true; gated.Arena = 0;
        Check(!Success(Buy(code, gated, Request("Tea"))), "Palace stage gate must be respected");
        Check(!Success(Buy(code, NewUser(), Request("Unknown"))), "Unknown ID");
        var invalidSeat = Request("Tomato"); invalidSeat["TargetSeatIndex"].asInt = -1;
        Check(!Success(Buy(code, NewUser(), invalidSeat)), "Invalid target seat");
        Check(!Success(Buy(code, NewUser(), Request("Tomato", target: 4))), "Invalid target player");
        foreach (string item in new[] { "Tomato", "Egg", "Cola", "Flower", "Heart", "Kiss", "Hammer" })
        {
            // Match the shipped client: no RequestId, SessionId or TargetPlayerIndex fields.
            var legacy = new FlexData();
            legacy["ItemId"].asString = item;
            legacy["TargetSeatIndex"].asInt = 1;
            var user = NewUser();
            Check(Success(Buy(code, user, legacy)), "Legacy public purchase " + item);
            Check(user.ClientFlexData["Resource"]["Coin"].asInt == 1000 - Rules(code)[item][0], "Legacy price unchanged");
        }
        var legacyPrices = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, int[]>>(
            (string)Catalog(code, NewUser())["Prices"]);
        Check(legacyPrices.Count == 17 && legacyPrices["Tomato"].SequenceEqual(new[] { 150, 0 }),
            "Legacy price parser accepts the extended catalog without reading Availability");
        var legacyPalace = Request("Tea"); legacyPalace["RequestId"].asString = "";
        Check(!Success(Buy(code, NewUser(), legacyPalace)), "Palace must not accept legacy unapproved flow");

        var configured = NewUser(); SetItem(configured, 14, true, 3);
        Rules(code)["Tea"] = new[] { 70, 0, 14, 4 };
        Check(!Success(Buy(code, configured, Request("Tea"))), "Changing server level takes effect without client config");
        SetItem(configured, 14, true, 4);
        Check(Success(Buy(code, configured, Request("Tea"))) && configured.ClientFlexData["Resource"]["Coin"].asInt == 930,
            "Configurable coin price");
        Rules(code)["Tea"] = new[] { 0, 5, 14, 4 };
        Check(Success(Buy(code, configured, Request("Tea"))) && configured.ClientFlexData["Resource"]["Coin"].asInt == 930 &&
            configured.ClientFlexData["Resource"]["Cash"].asInt == 95, "Configurable cash price");
        Check(configured.ClientFlexData["CashHistory"]["Recent"].asStringDef("") != "", "Cash history retained");
        Rules(code)["Tea"] = new[] { 70, 5, 14, 4 };
        Check(!Success(Buy(code, configured, Request("Tea"))) && configured.ClientFlexData["Resource"]["Coin"].asInt == 930 &&
            configured.ClientFlexData["Resource"]["Cash"].asInt == 95, "Do not charge two currencies while showing only one");
        Rules(code)["Tea"] = new[] { -1, 0, 14, 3 };
        Check(!Success(Buy(code, configured, Request("Tea"))), "Invalid config must never credit money");
        code = new EntityCode();

        var parallel = NewUser(); SetItem(parallel, 14, true, thresholds["Tea"]);
        var repeated = Request("Tea");
        var outcomes = new bool[32];
        Parallel.For(0, outcomes.Length, i => outcomes[i] = Success(Buy(code, parallel, repeated)));
        Check(outcomes.All(ok => ok) && parallel.ClientFlexData["Resource"]["Coin"].asInt == 850, "Concurrent retry must charge once");
        string receipt = repeated["RequestId"].asString;
        Check(Verify(code, parallel, receipt), "Receivers can validate the paid approval");
        Check(!Verify(code, parallel, receipt, target: 2), "Wrong target approval");
        Check(!Verify(code, parallel, receipt, session: "other"), "Wrong match approval");
        Check(!Verify(code, parallel, receipt, item: "GoldRain"), "Wrong item approval");
        Check(!Verify(code, NewUser(), receipt), "Wrong sender approval");
        Check(!Verify(code, parallel, Guid.NewGuid().ToString("N")), "Missing payment approval");
        var receipts = JObject.Parse(parallel.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asString);
        receipts[receipt]["CreatedUtcTicks"] = DateTime.UtcNow.AddSeconds(-121).Ticks;
        parallel.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asString = receipts.ToString();
        Check(!Verify(code, parallel, receipt), "Expired visual approval");
        Check(!Success(Buy(code, parallel, repeated)) && parallel.ClientFlexData["Resource"]["Coin"].asInt == 850, "Expired retry must not charge again");

        var buyer = NewUser(); SetItem(buyer, 14, true, thresholds["Tea"]);
        var entity = new Entity { User = buyer };
        Tetra.TetraServer.EntityManager.Entity = entity;
        Dictionary<string, ThrowableNetworkManager.Offer> offers = null;
        ThrowableNetworkManager.FetchThrowableCatalog(result => offers = result, error => { throw new Exception(error); });
        Check(offers.Count == 17 && offers["Tea"].unlocked && offers["Tea"].requiredLevel == thresholds["Tea"], "Client parses personalized server catalog");
        var oldCatalog = ThrowableNetworkManager.ParseCatalog(new JObject { ["Prices"] = "{\"Tomato\":[150,0],\"Tea\":[150,0]}" });
        Check(oldCatalog["Tomato"].unlocked && !oldCatalog["Tea"].unlocked, "Missing unlock metadata must not unlock palace gifts");
        string attempt = Guid.NewGuid().ToString("N"), approvedId = null;
        bool retryable = false;
        entity.DropNextBuyReply = true;
        ThrowableNetworkManager.BuyAndThrowItem("Tea", 1, "session", 1, attempt, id => approvedId = id, (error, retry) => retryable = retry);
        Check(retryable && approvedId == null && buyer.ClientFlexData["Resource"]["Coin"].asInt == 850, "Lost reply retains payment ID for retry");
        ThrowableNetworkManager.BuyAndThrowItem("Tea", 1, "session", 1, attempt, id => approvedId = id, (error, retry) => { throw new Exception(error); });
        Check(approvedId == attempt && buyer.ClientFlexData["Resource"]["Coin"].asInt == 850, "Client retry retrieves same approval");

        var session = new HokmGameSession(); session.Members[0].AccountId = buyer.Id;
        session.Net_ThrowItem(0, 1, "Tea");
        Check(session.Received == 0, "Legacy broadcast cannot display palace gifts");
        session.Net_ThrowApprovedItem(0, 1, "Tea", approvedId);
        session.Net_ThrowApprovedItem(0, 1, "Tea", approvedId);
        Check(session.Received == 1 && entity.VerifyCalls == 1, "Approved effect displays once");
        session.Net_ThrowApprovedItem(0, 2, "Tea", Guid.NewGuid().ToString("N"));
        Check(session.Received == 1, "Unpaid broadcast must be ignored");
        session.RequestThrowItem(1, "Tomato", approvedId);
        Check(session.LastNetCall == "Net_ThrowItem", "Public gifts retain mixed-version network path");
        session.RequestThrowItem(1, "Tea", approvedId);
        Check(session.LastNetCall == "Net_ThrowApprovedItem", "Palace gifts use approved network path");

        var defaults = new ThrowableDatabase.ThrowableItem();
        Check(defaults.rotateDuringFlight && defaults.hitSoundDelay == 0 && defaults.shakeTarget &&
            defaults.presentation == ThrowableDatabase.PresentationMode.FlyToTarget, "Existing item defaults");
        var row = new GameObject().AddComponent<ThrowableItemUI>();
        row.iconImage = new GameObject().AddComponent<UnityEngine.UI.Image>();
        row.priceText = new GameObject().AddComponent<TMPro.TextMeshProUGUI>();
        row.currencyIcon = new GameObject().AddComponent<UnityEngine.UI.Image>();
        row.itemButton = new GameObject().AddComponent<UnityEngine.UI.Button>();
        row.Setup(defaults, 150, new Sprite(), 1, (id, seat, sprite) => { });
        row.SetAvailability(null, false);
        Check(!row.itemButton.interactable && row.priceText.text == "—", "Missing price must not appear free or purchasable");
        row.SetAvailability(new ThrowableNetworkManager.Offer { available = true, unlocked = false, requiredLevel = 3 }, false);
        Check(row.itemButton.interactable && row.priceText.text.Contains("3") && !row.currencyIcon.gameObject.activeSelf, "Locked row stays clickable to explain its requirement");
        row.Setup(defaults, 150, new Sprite(), 1, (id, seat, sprite) => { });
        row.SetAvailability(offers["Tea"], false);
        Check(row.itemButton.interactable && row.priceText.text == "150" && row.currencyIcon.gameObject.activeSelf, "Unlocked row shows price");
        row.SetAvailability(offers["Tea"], true);
        Check(!row.itemButton.interactable, "Pending purchase disables repeated clicks");
        var panel = new GameObject().AddComponent<ThrowablePanelUI>();
        panel.notificationText = new GameObject().AddComponent<RTLTMPro.RTLTextMeshPro>();
        panel.notificationGroup = panel.notificationText.gameObject.AddComponent<CanvasGroup>();
        var localizedNotice = panel.notificationText.gameObject.AddComponent<RTLLocalizationStudio.LocalizedLabel>();
        var lockedCatalogServer = new EntityCode();
        var lockedCatalogUser = NewUser();
        var panelOffers = ThrowableNetworkManager.ParseCatalog(Catalog(lockedCatalogServer, lockedCatalogUser));
        var lockedOffer = panelOffers["Tea"];
        SetField(panel, "offers", panelOffers);
        var select = typeof(ThrowablePanelUI).GetMethod("OnItemSelected", BindingFlags.NonPublic | BindingFlags.Instance);
        row.lockIndicator = new GameObject();
        row.Setup(defaults, 150, new Sprite(), 1, (id, seat, sprite) => select.Invoke(panel, new object[] { "Tea", seat, sprite }));
        row.SetAvailability(lockedOffer, false);
        Check(row.lockIndicator.activeSelf && row.itemButton.interactable && !row.priceText.gameObject.activeSelf && !row.currencyIcon.gameObject.activeSelf, "Locked overlay allows clicks and hides the price and currency");
        int beforeLockedClick = buyer.ClientFlexData["Resource"]["Coin"].asInt;
        row.itemButton.onClick.Invoke();
        Check(panel.notificationText.gameObject.activeSelf &&
            panel.notificationText.text == "برای استفاده از این پک، ابتدا کارت قصر خود را به لول 5 برسانید." &&
            buyer.ClientFlexData["Resource"]["Coin"].asInt == beforeLockedClick,
            "Clicking the locked overlay shows the requested message with the server level without buying");
        Check(panel.notificationGroup.alpha == 1 && !panel.notificationGroup.blocksRaycasts && !panel.notificationText.raycastTarget &&
            localizedNotice.Refreshes == 1, "Notification remains visible, localized and does not intercept clicks");
        Rules(lockedCatalogServer)["Tea"][3] = 6;
        panelOffers = ThrowableNetworkManager.ParseCatalog(Catalog(lockedCatalogServer, lockedCatalogUser));
        SetField(panel, "offers", panelOffers);
        row.itemButton.onClick.Invoke();
        Check(panel.notificationText.text == "برای استفاده از این پک، ابتدا کارت قصر خود را به لول 6 برسانید." &&
            panel.Coroutines.Count == 1, "Latest server level replaces the notice and restarts its timer");
        var hideNotice = panel.Coroutines[0];
        Check(hideNotice.Current is WaitForSecondsRealtime, "Notification timeout runs independently of game time");
        hideNotice.MoveNext();
        Check(!panel.notificationText.gameObject.activeSelf && panel.notificationGroup.alpha == 0, "Notification disappears after its duration");
        Rules(lockedCatalogServer)["Gramophone"][3] = 7;
        panelOffers = ThrowableNetworkManager.ParseCatalog(Catalog(lockedCatalogServer, lockedCatalogUser));
        SetField(panel, "offers", panelOffers);
        select.Invoke(panel, new object[] { "Gramophone", 1, new Sprite() });
        Check(panel.notificationText.text == "برای استفاده از این پک، ابتدا کارت قصر خود را به لول 7 برسانید.",
            "Selecting a different throwable uses that item's server requirement");
        row.SetAvailability(offers["Tea"], false);
        Check(!row.lockIndicator.activeSelf, "Unlocked gift hides the overlay");
        var animator = new ThrowableAnimator();
        SetField(animator, "profileAnchors", new[] { new GameObject().transform, new GameObject().transform, new GameObject().transform, new GameObject().transform });
        var itemData = new ThrowableDatabase.ThrowableItem { flyPrefab = new GameObject(), hitSound = new AudioClip(), shakeTarget = false };
        LeanTween.Moves = LeanTween.Rotations = LeanTween.Shakes = 0;
        animator.PlayThrowAnimation(0, 1, itemData);
        Check(LeanTween.Moves == 1 && LeanTween.Rotations == 1, "Default flight keeps original rotation");
        itemData.rotateDuringFlight = false;
        animator.PlayThrowAnimation(0, 1, itemData);
        Check(LeanTween.Moves == 2 && LeanTween.Rotations == 1, "Unchecked rotation still flies without spinning");
        itemData.presentation = ThrowableDatabase.PresentationMode.AtTarget;
        itemData.hitSoundDelay = 4;
        var audioObject = new GameObject();
        var audioManager = audioObject.AddComponent<HokmAudioManager>();
        CallAudio(audioManager, "Awake");
        var testSfx = (AudioSource)typeof(HokmAudioManager).GetField("sfxSource", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(audioManager);
        testSfx.Played = 0;
        animator.PlayThrowAnimation(0, 1, itemData);
        Check(LeanTween.Moves == 2 && LeanTween.Shakes == 0 && testSfx.Played == 0, "At-target effect has no flight, shake or immediate sound");
        Check(animator.Coroutines.Count == 1 && ((WaitForSeconds)animator.Coroutines[0].Current).Seconds == 4 && LeanTween.Delay >= 4, "Sound delay is measured from Hit and survives clip lifetime");
        animator.Coroutines[0].MoveNext();
        Check(testSfx.Played == 1, "Delayed sound plays once");
        itemData.hitSoundDelay = 0;
        animator.PlayThrowAnimation(0, 1, itemData);
        Check(testSfx.Played == 2, "Zero delay preserves immediate sound");
        CheckMusicDucking(audioManager, animator, itemData);
        CheckHafez();
        CheckGiftPanel();
        CheckGiftPanelPositioning();
        CheckRedCarpet();
        Console.WriteLine(checks + " throwable checks passed (actual server/client code with in-memory Tetra/Unity stand-ins).");
    }
}

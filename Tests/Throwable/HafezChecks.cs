using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class ThrowableChecks
{
    private static void CheckHafez()
    {
        var code = new EntityCode();
        var owner = NewUser();
        SetItem(owner, 11, true, 6);
        foreach (var invalid in new[] { "", "bad key", "<tag>", new string('a', 65) })
        {
            var bad = Request("HafezFortune");
            bad["ContentId"].asString = invalid;
            Check(!Success(Buy(code, owner, bad)) && owner.ClientFlexData["Resource"]["Coin"].asInt == 1000,
                "Invalid fortune key must fail before payment");
        }
        var request = Request("HafezFortune");
        var approval = Buy(code, owner, request);
        string receipt = (string)approval["ReceiptId"];
        Check(Success(approval) && (string)approval["ContentId"] == "hafez-001", "Purchase returns the bound fortune key");
        request["ContentId"].asString = "hafez-002";
        Check(!Success(Buy(code, owner, request)) && owner.ClientFlexData["Resource"]["Coin"].asInt == 850,
            "A retry cannot change the approved fortune or charge again");

        var entity = new Entity { User = owner, Code = code };
        Tetra.TetraServer.EntityManager.Entity = entity;
        string receivedContent = null;
        ThrowableNetworkManager.VerifyThrowableContent(owner.Id, "session", 1, "HafezFortune", receipt,
            (approved, content) => { if (approved) receivedContent = content; });
        Check(receivedContent == "hafez-001", "Receivers read the stored key from the server");
        var session = new HokmGameSession();
        session.Members[0].AccountId = owner.Id;
        int contentEvents = 0;
        session.OnThrowableContentReceived += value =>
        {
            Check(value.itemId == "HafezFortune" && value.senderIndex == 0 && value.targetIndex == 1 &&
                value.contentId == "hafez-001", "Game event carries only the server-verified fortune key");
            contentEvents++;
        };
        session.Net_ThrowItem(0, 1, "HafezFortune");
        Check(contentEvents == 0, "Legacy packets cannot bypass Hafez payment");
        session.Net_ThrowApprovedItem(0, 1, "HafezFortune", receipt);
        session.Net_ThrowApprovedItem(0, 1, "HafezFortune", receipt);
        Check(contentEvents == 1, "Duplicate packets display the same fortune once");
        session.Net_ThrowApprovedItem(0, 1, "HafezFortune", Guid.NewGuid().ToString("N"));
        Check(contentEvents == 1, "Unpaid fortune packets cannot display a book");

        string retry = Guid.NewGuid().ToString("N"), approvedReceipt = null;
        bool retryable = false;
        entity.DropNextBuyReply = true;
        ThrowableNetworkManager.BuyAndThrowItem("HafezFortune", 1, "session", 1, retry,
            id => approvedReceipt = id, (error, canRetry) => retryable = canRetry, "hafez-002");
        Check(retryable && approvedReceipt == null && owner.ClientFlexData["Resource"]["Coin"].asInt == 700,
            "Lost fortune approval charges once and permits retry");
        ThrowableNetworkManager.BuyAndThrowItem("HafezFortune", 1, "session", 1, retry,
            id => approvedReceipt = id, (error, canRetry) => { throw new Exception(error); }, "hafez-002");
        Check(approvedReceipt == retry && owner.ClientFlexData["Resource"]["Coin"].asInt == 700,
            "Retry recovers the original fortune without another payment");

        // Previously stored receipts have no ContentId; unrelated items must still verify and retry.
        SetItem(owner, 14, true, 5);
        var teaRequest = Request("Tea");
        string teaReceipt = (string)Buy(code, owner, teaRequest)["ReceiptId"];
        var ledger = JObject.Parse(owner.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asString);
        ((JObject)ledger[teaReceipt]).Remove("ContentId");
        owner.ServerFlexData["ThrowableSafe"]["ReceiptsJson"].asString = ledger.ToString();
        int previousCoins = owner.ClientFlexData["Resource"]["Coin"].asInt;
        Check(Verify(code, owner, teaReceipt) && Success(Buy(code, owner, teaRequest)) &&
            previousCoins == owner.ClientFlexData["Resource"]["Coin"].asInt, "Pre-Hafez receipts remain usable");

        var collection = new HafezFortuneCollection();
        Check(!collection.TryPickRandomId(out _), "An empty collection has no payable fortune");
        collection.fortunes = null;
        Check(!collection.TryPickRandomId(out _) && collection.Find("a") == null, "Missing collection list fails safely");
        var first = new HafezFortuneCollection.Fortune { id = "a", title = "عنوان", verse = "شعر", interpretation = "تعبیر" };
        var second = new HafezFortuneCollection.Fortune { id = "b", verse = "شعر دوم" };
        collection.fortunes = new List<HafezFortuneCollection.Fortune> {
            null, first, second, new HafezFortuneCollection.Fortune { id = "no-verse", verse = " " },
            new HafezFortuneCollection.Fortune { id = "bad key", verse = "متن" }
        };
        var picked = new HashSet<string>();
        for (int i = 0; i < 30; i++)
        {
            collection.TryPickRandomId(out string id);
            picked.Add(id);
        }
        Check(picked.SetEquals(new[] { "a", "b" }), "Random selection excludes invalid IDs and empty verses");
        collection.fortunes.Reverse();
        Check(collection.Find("a") == first, "Reordering entries never changes fortune identity");
        var duplicate = new HafezFortuneCollection.Fortune { id = "a", verse = "دیگر" };
        collection.fortunes.Add(duplicate);
        typeof(HafezFortuneCollection).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(collection, null);
        Check(first.id == "a" && duplicate.id != "a" && HafezFortuneCollection.IsValidId(duplicate.id),
            "Inspector validation repairs duplicated keys without changing the existing key");

        var go = new GameObject();
        var view = go.AddComponent<HafezFortuneView>();
        var verse = new GameObject().AddComponent<RTLTMPro.RTLTextMeshPro>();
        view.verseText = verse;
        view.Initialize(collection, "a");
        Check(verse.text == first.verse && !verse.text.Contains(first.title) && !verse.text.Contains(first.interpretation),
            "The bubble displays only the selected verse, without title or interpretation");
        Check(verse.Farsi && verse.ForceFix && verse.PreserveNumbers, "Persian text enables the project's RTL rendering");
        Check(Math.Abs(view.MinimumLifetime - 9f) < .001f, "Default reading time starts after the slip and bubble reveal");
        verse.textInfo.pageCount = 3;
        view.Initialize(collection, "a");
        Check(verse.pageToDisplay == 1 && verse.overflowMode == TMPro.TextOverflowModes.Page &&
            Math.Abs(view.MinimumLifetime - 13f) < .001f, "Long verses page automatically and extend the bubble lifetime");
        view.OnHit();
        var pages = view.Coroutines[0];
        Check(pages.Current is WaitForSeconds opening && Math.Abs(opening.Seconds - 1f) < .001f, "Paging waits for the slip and bubble reveal");
        pages.MoveNext();
        Check(pages.Current is WaitForSeconds wait && wait.Seconds == 4 && verse.pageToDisplay == 1, "The first page gets a full reading interval");
        pages.MoveNext();
        Check(verse.pageToDisplay == 2, "The verse advances to its second page");
        pages.MoveNext();
        Check(verse.pageToDisplay == 3, "The complete verse reaches its last page");
        view.Initialize(collection, "missing");
        Check(verse.text.Contains("موجود نیست") && verse.text.Contains("به‌روز"), "Unknown keys request an update instead of showing a different fortune");

        go.AddComponent<Canvas>();
        go.transform.rect = new Rect { width = 400, height = 300 };
        var panel = new GameObject().transform;
        panel.rect = new Rect { width = 560, height = 336 };
        panel.position = new Vector3(190, 140, 0);
        view.readingPanel = panel;
        view.OnHit();
        Check(panel.position.x == 190 && panel.position.y == 140 && panel.localScale.x == 1,
            "The impact frame stays on the recipient before easing away from the screen edge");
        var fit = view.Coroutines[view.Coroutines.Count - 1];
        int frames = 0;
        while (fit.MoveNext() && frames++ < 60) { }
        Check(frames < 60, "Fitting the presentation finishes in a short transition");
        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
        Check(panel.localScale.x < 1 && corners[0].x >= -182.01f && corners[2].x <= 182.01f &&
            corners[0].y >= -132.01f && corners[2].y <= 132.01f,
            "The complete bubble presentation fits inside a small canvas and shifts away from screen edges");
    }
}

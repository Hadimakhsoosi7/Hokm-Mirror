using System.Collections;
using System.Collections.Generic;
using Hokm;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runs a TutorialScript on the real game scene: shows coach messages (pausing the session),
/// tells HokmGameSession which moves are forced, and ends the tutorial after one round.
/// Added at runtime by HokmGameSession when a tutorial is pending.
/// </summary>
public class ModeTutorialDirector : MonoBehaviour
{
    private const int SortingOrder = 1000;

    private HokmGameSession session;
    private TutorialScript script;
    private HokmUIManager ui;

    private readonly Queue<string> messages = new Queue<string>();
    private readonly HashSet<int> beforeShown = new HashSet<int>();
    private bool showingMessage;
    private string hint;
    private int bidCursor;
    private bool trumpChosen;
    private bool trumpHintShown;
    private bool discardDone;
    private bool flameShown;
    private bool freePlayShown;
    private bool finished;

    private RectTransform coachBox;
    private TMP_Text coachText;
    private Button continueButton;
    private TMP_Text continueLabel;
    private Button retryButton;
    private GameObject blocker;

    private int Me => session.MyPlayerIndex;
    private int observedStep, mistakes;
    private double stepAt;
    private void EndStep(string action)
    {
        if (observedStep == 0 || script == null) return;
        AnalyticsManager.Track("tutorial_step", new { schema_v = 2, kind = "mode", mode = script.modeName,
            step = observedStep, action, mistakes, active_ms = (int)((Time.unscaledTimeAsDouble - stepAt) * 1000) });
        observedStep = 0;
    }

    private int TrickIndex => session.TrickNumber;
    private bool InScriptedTrick => TrickIndex < script.tricks.Count;

    public void Begin(HokmGameSession owner, TutorialScript tutorialScript)
    {
        session = owner;
        script = tutorialScript;
        AnalyticsManager.Track("tutorial_started", new { mode = script.modeName });
        foreach (string line in script.intro) messages.Enqueue(line);
    }

    private void Start()
    {
        ui = FindObjectOfType<HokmUIManager>();
        BuildUI();
        Subscribe();
        StartCoroutine(RewireGameUI());
        ShowNext();
    }

    private void Update()
    {
        session.FlushTutorialCalls();
    }

    private void LateUpdate()
    {
        if (ui == null || finished) return;

        if (ui.reconnectingPanel != null && ui.reconnectingPanel.activeSelf) ui.reconnectingPanel.SetActive(false);
        if (ui.btnReDeal != null && ui.btnReDeal.gameObject.activeSelf) ui.btnReDeal.gameObject.SetActive(false);

        if (ui.addFriendButtons != null)
        {
            foreach (Button button in ui.addFriendButtons)
            {
                if (button != null && button.gameObject.activeSelf) button.gameObject.SetActive(false);
            }
        }

        EnforceTrumpButtons();
        EnforceBidButtons();
    }

    // ---------- Questions from the session ----------

    public List<Card> FilterPlayerCards(List<Card> playable)
    {
        if (!InScriptedTrick) return playable;

        Card forced = script.tricks[TrickIndex].cards[Me];
        if (playable.Contains(forced)) return new List<Card> { forced };

        Debug.LogError($"[ModeTutorial] Scripted card {forced.ToShortString()} is not playable for the player.");
        return playable;
    }

    public bool AllowsPlayerCard(Card card)
    {
        if (!InScriptedTrick) return true;
        bool allowed = script.tricks[TrickIndex].cards[Me].Equals(card);
        if (!allowed && observedStep > 0) mistakes++;
        if (!allowed) Warn("کارت مشخص‌شده را بازی کن.");
        return allowed;
    }

    public Card ScriptedCard(int playerIndex) =>
        InScriptedTrick ? script.tricks[TrickIndex].cards[playerIndex] : null;

    public bool AllowsTrump(int suitIndex)
    {
        if (script.trumpHint == null || trumpChosen) return true;
        bool allowed = suitIndex == (int)script.trump;
        if (!allowed) Warn("خال مشخص‌شده را حکم کن.");
        return allowed;
    }

    public bool AllowsBid(int bid)
    {
        if (bidCursor >= script.bids.Count || script.bids[bidCursor].Key != Me) return true;
        bool allowed = script.bids[bidCursor].Value == bid;
        if (!allowed) Warn("پیشنهاد مشخص‌شده را انتخاب کن.");
        return allowed;
    }

    public int? ScriptedBid(int playerIndex)
    {
        if (bidCursor >= script.bids.Count || script.bids[bidCursor].Key != playerIndex) return null;
        return script.bids[bidCursor].Value;
    }

    public bool AllowsDiscard(List<Card> cards)
    {
        if (script.discards.Count == 0 || discardDone) return true;

        bool allowed = cards.Count == script.discards.Count;
        foreach (Card card in script.discards)
        {
            if (!cards.Contains(card)) allowed = false;
        }

        if (!allowed) Warn("همان ۴ کارتی را که گفته شد کنار بگذار.");
        return allowed;
    }

    public void OnRoundEnded(bool won)
    {
        EndStep("finish");
        if (!finished) AnalyticsManager.Track("tutorial_finished", new { mode = script.modeName, result = won ? "win" : "loss" });
        finished = true;
        hint = null;
        messages.Clear();

        if (won) ModeTutorialLaunch.MarkDone(script.modeName);

        string text = won
            ? script.winText
            : "این بار نشد! اشکالی ندارد؛ یک بار دیگر امتحان کن.";

        ShowCoach(text, true);
        blocker.SetActive(true);
        continueLabel.text = "بازگشت به منو";
        continueButton.onClick.RemoveAllListeners();
        continueButton.onClick.AddListener(ModeTutorialLaunch.ExitToMenu);

        ((RectTransform)continueButton.transform).anchoredPosition = new Vector2(190f, 20f);
        ((RectTransform)retryButton.transform).anchoredPosition = new Vector2(-190f, 20f);
        retryButton.gameObject.SetActive(true);
        retryButton.onClick.RemoveAllListeners();
        retryButton.onClick.AddListener(() => ModeTutorialLaunch.Start(script.modeName));
    }

    // ---------- Session events ----------

    private void Subscribe()
    {
        session.OnHakemMustChooseTrump += HandleTrumpChoice;
        session.OnTrumpChosen += HandleTrumpChosen;
        session.OnBiddingChanged += HandleBiddingChanged;
        session.OnBidPlaced += HandleBidPlaced;
        session.OnKittyChanged += HandleKittyChanged;
        session.OnKittyDiscarded += HandleKittyDiscarded;
        session.OnTurnChanged += HandleTurnChanged;
        session.OnCardPlayed += HandleCardPlayed;
        session.OnTrickWon += HandleTrickWon;
        session.OnBonusCardsGranted += HandleBonusCards;
    }

    private void OnDestroy()
    {
        if (session == null) return;
        session.OnHakemMustChooseTrump -= HandleTrumpChoice;
        EndStep("interrupt");
        if (!finished && script != null) AnalyticsManager.Track("tutorial_interrupted", new { schema_v = 2, mode = script.modeName, reason = "unknown" });
        session.OnTrumpChosen -= HandleTrumpChosen;
        session.OnBiddingChanged -= HandleBiddingChanged;
        session.OnBidPlaced -= HandleBidPlaced;
        session.OnKittyChanged -= HandleKittyChanged;
        session.OnKittyDiscarded -= HandleKittyDiscarded;
        session.OnTurnChanged -= HandleTurnChanged;
        session.OnCardPlayed -= HandleCardPlayed;
        session.OnTrickWon -= HandleTrickWon;
        session.OnBonusCardsGranted -= HandleBonusCards;
    }

    private void HandleTrumpChoice(int hakem, List<Card> cards)
    {
        if (hakem != Me || trumpChosen || trumpHintShown) return;
        trumpHintShown = true;

        foreach (string line in script.beforeTrump) Enqueue(line);
        SetHint(script.trumpHint);
    }

    private void HandleTrumpChosen(Suit suit)
    {
        if (trumpChosen) return;
        trumpChosen = true;
        SetHint(null);
        Enqueue(script.afterTrump);
    }

    private void HandleBiddingChanged()
    {
        if (!session.IsLocalBidTurn) return;
        if (bidCursor < script.bids.Count && script.bids[bidCursor].Key == Me) SetHint(script.bidHint);
    }

    private void HandleBidPlaced(int playerIndex, int bid)
    {
        if (bidCursor < script.bids.Count && script.bids[bidCursor].Key == playerIndex) bidCursor++;
        if (playerIndex == Me) SetHint(null);

        if (session.CurrentAuction != null && session.CurrentAuction.IsComplete) Enqueue(script.afterBidding);
    }

    private void HandleKittyChanged()
    {
        if (!discardDone && session.IsLocalKittyTurn && script.discardHint != null) SetHint(script.discardHint);
    }

    private void HandleKittyDiscarded(int playerIndex)
    {
        if (playerIndex != Me || discardDone) return;
        discardDone = true;
        SetHint(null);
        Enqueue(script.afterDiscard);
    }

    private void HandleTurnChanged(int playerIndex)
    {
        if (playerIndex < 0 || session.CurrentPhase != GamePhase.Playing || finished) return;

        int index = TrickIndex;
        if (index < script.tricks.Count)
        {
            bool trickStart = session.CurrentTrick != null && session.CurrentTrick.PlayedCards.Count == 0;
            if (trickStart && beforeShown.Add(index))
            {
                observedStep = index + 1;
                mistakes = 0;
                stepAt = Time.unscaledTimeAsDouble;
                AnalyticsManager.Track("tutorial_step", new { schema_v = 2, kind = "mode", mode = script.modeName, step = observedStep, action = "start" });
                Enqueue(script.tricks[index].before);
            }
            if (playerIndex == Me) SetHint(script.tricks[index].hint);
            return;
        }

        if (!freePlayShown)
        {
            freePlayShown = true;
            Enqueue(script.freePlayText);
        }
    }

    private void HandleCardPlayed(int playerIndex, Card card, int cutLevel)
    {
        if (playerIndex == Me) SetHint(null);
    }

    private void HandleTrickWon(int winner, int team0Tricks, int team1Tricks)
    {
        // TrickNumber already counts the trick that was just won.
        int index = TrickIndex - 1;
        if (observedStep == index + 1) EndStep("finish");
        if (index >= 0) AnalyticsManager.Track("tutorial_trick", new { mode = script.modeName, trick = index + 1 });
        if (index >= 0 && index < script.tricks.Count) Enqueue(script.tricks[index].after);
    }

    private void HandleBonusCards(List<Card> cards)
    {
        if (flameShown) return;
        flameShown = true;
        Enqueue(script.flameText);
    }

    // ---------- Coach messages ----------

    private void Enqueue(string text)
    {
        if (string.IsNullOrEmpty(text) || finished) return;
        messages.Enqueue(text);
        if (!showingMessage) ShowNext();
    }

    private void ShowNext()
    {
        if (finished) return;

        if (messages.Count == 0)
        {
            showingMessage = false;
            blocker.SetActive(false);
            session.TimeScale = 1f;
            ShowCoach(hint, false);
            return;
        }

        showingMessage = true;
        session.TimeScale = 0f;
        blocker.SetActive(true);
        ShowCoach(messages.Dequeue(), true);
    }

    private void SetHint(string text)
    {
        hint = text;
        if (!showingMessage && !finished) ShowCoach(hint, false);
    }

    private void ShowCoach(string text, bool withButton)
    {
        bool show = !string.IsNullOrEmpty(text);
        coachBox.gameObject.SetActive(show);
        continueButton.gameObject.SetActive(show && withButton);
        retryButton.gameObject.SetActive(false);
        if (!show) return;

        coachText.text = text;
        LeanTween.cancel(coachBox.gameObject);
        coachBox.localScale = Vector3.one * 0.92f;
        LeanTween.scale(coachBox, Vector3.one, 0.2f).setEaseOutBack();
    }

    private void Warn(string text)
    {
        if (ui != null) ui.ShowWarningToast(text);
    }

    // ---------- Game UI ----------

    private IEnumerator RewireGameUI()
    {
        yield return null;

        // Giving up must never send a match result or a penalty from the tutorial.
        if (ui != null && ui.btnConfirmGiveUp != null)
        {
            ui.btnConfirmGiveUp.onClick.RemoveAllListeners();
            ui.btnConfirmGiveUp.onClick.AddListener(ModeTutorialLaunch.ExitToMenu);
        }
    }

    private void EnforceTrumpButtons()
    {
        if (trumpChosen || script.trumpHint == null) return;
        if (session.CurrentPhase != GamePhase.ChoosingTrump || session.HakemIndex != Me) return;

        Button[] buttons = { ui.btnClubs, ui.btnDiamonds, ui.btnHearts, ui.btnSpades };
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null) buttons[i].interactable = i == (int)script.trump;
        }
    }

    private void EnforceBidButtons()
    {
        if (!session.IsLocalBidTurn) return;
        if (bidCursor >= script.bids.Count || script.bids[bidCursor].Key != Me) return;

        IAuction auction = session.CurrentAuction;
        int forced = script.bids[bidCursor].Value;
        bool shelem = auction is ShelemAuction;
        Button[] buttons = shelem ? ui.shelemBidButtons : ui.bidButtons;
        Button pass = shelem ? ui.btnShelemBidPass : ui.btnBidPass;

        if (buttons != null)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                int bid = auction.FirstBid + i * auction.BidStep;
                buttons[i].interactable = bid == forced && auction.IsLegalBid(bid);
            }
        }

        if (pass != null) pass.interactable = forced == Auction.PassBid;
    }

    private void BuildUI()
    {
        var canvasObject = new GameObject("ModeTutorialCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        CanvasScaler gameScaler = ui != null ? ui.GetComponentInParent<CanvasScaler>() : null;
        if (gameScaler == null) gameScaler = FindObjectOfType<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = gameScaler != null ? gameScaler.referenceResolution : new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = gameScaler != null ? gameScaler.matchWidthOrHeight : 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        blocker = NewUI("Blocker", canvasObject.transform);
        Stretch((RectTransform)blocker.transform, Vector2.zero, Vector2.one);
        blocker.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
        blocker.SetActive(false);

        GameObject box = NewUI("CoachBox", canvasObject.transform);
        coachBox = (RectTransform)box.transform;
        coachBox.anchorMin = new Vector2(0.04f, 0.70f);
        coachBox.anchorMax = new Vector2(0.96f, 0.70f);
        coachBox.pivot = new Vector2(0.5f, 0.5f);
        coachBox.sizeDelta = new Vector2(0f, 360f);
        var boxImage = box.AddComponent<Image>();
        Image template = FindPanelImage();
        if (template != null)
        {
            boxImage.sprite = template.sprite;
            boxImage.type = template.type;
            boxImage.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
        }
        else
        {
            boxImage.color = new Color(0.12f, 0.08f, 0.05f, 0.95f);
        }

        GameObject textObject = NewUI("Text", box.transform);
        var textRect = (RectTransform)textObject.transform;
        Stretch(textRect, Vector2.zero, Vector2.one);
        textRect.offsetMin = new Vector2(40f, 110f);
        textRect.offsetMax = new Vector2(-40f, -30f);
        var text = textObject.AddComponent<RTLTextMeshPro>();
        if (ui != null && ui.toastMessageText != null) text.font = ui.toastMessageText.font;
        text.enableAutoSizing = true;
        text.fontSizeMin = 26f;
        text.fontSizeMax = 44f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.color = Color.white;
        text.raycastTarget = false;
        coachText = text;

        continueButton = CreateButton(box.transform, "ContinueButton", "ادامه", new Vector2(0f, 20f));
        continueLabel = continueButton.GetComponentInChildren<TMP_Text>(true);
        continueButton.onClick.AddListener(ShowNext);

        retryButton = CreateButton(box.transform, "RetryButton", "دوباره", new Vector2(0f, 20f));
        retryButton.gameObject.SetActive(false);

        box.SetActive(false);
    }

    private Image FindPanelImage()
    {
        if (ui == null) return null;
        GameObject[] candidates = { ui.giveUpConfirmPanel, ui.warningToastPanel, ui.toastMessagePanel };
        foreach (GameObject candidate in candidates)
        {
            Image image = candidate != null ? candidate.GetComponent<Image>() : null;
            if (image != null && image.sprite != null) return image;
        }

        return null;
    }

    private Button CreateButton(Transform parent, string name, string label, Vector2 position)
    {
        GameObject buttonObject;
        if (ui != null && ui.btnConfirmGiveUp != null)
        {
            buttonObject = Instantiate(ui.btnConfirmGiveUp.gameObject, parent, false);
        }
        else
        {
            buttonObject = NewUI(name, parent);
            buttonObject.AddComponent<Image>().color = new Color(0.3f, 0.75f, 0.3f);
            buttonObject.AddComponent<Button>();
            GameObject labelObject = NewUI("Label", buttonObject.transform);
            Stretch((RectTransform)labelObject.transform, Vector2.zero, Vector2.one);
            var labelText = labelObject.AddComponent<RTLTextMeshPro>();
            if (ui != null && ui.toastMessageText != null) labelText.font = ui.toastMessageText.font;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.fontSize = 40f;
        }

        buttonObject.name = name;
        buttonObject.SetActive(true);
        var rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = position;
        if (rect.sizeDelta.x < 10f || rect.sizeDelta.y < 10f) rect.sizeDelta = new Vector2(320f, 90f);

        var button = buttonObject.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.interactable = true;

        TMP_Text labelComponent = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (labelComponent != null) labelComponent.text = label;
        return button;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

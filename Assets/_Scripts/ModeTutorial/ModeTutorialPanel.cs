using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// How-to-play popup of a game mode: picture on top, text below, one dot per slide.
/// Pages follow Persian order: the next slide is on the left, and a swipe to the right moves forward.
/// </summary>
public class ModeTutorialPanel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("References")]
    public CanvasGroup canvasGroup;
    public RectTransform window;
    public TMP_Text titleText;
    public Image slideImage;
    public TMP_Text slideText;
    public CanvasGroup slideGroup;
    public RectTransform dotsParent;
    public Image dotTemplate;
    public Button nextButton;
    public Button previousButton;
    public Button[] closeButtons;
    public Button tutorialGameButton;
    public TMP_Text tutorialGameLabel;

    [Header("Look")]
    public Color activeDotColor = Color.white;
    public Color inactiveDotColor = new Color(1f, 1f, 1f, 0.3f);
    public float activeDotScale = 1.35f;
    public float swipeThreshold = 80f;
    public string tutorialGameText = "بازی آموزشی";
    public string comingSoonText = "به‌زودی";

    private readonly List<Image> dots = new List<Image>();
    private ModeTutorialData data;
    private int currentSlide;
    private bool isInitialized;

    public bool IsOpen => gameObject.activeSelf;

    public void Open(ModeTutorialData tutorial)
    {
        if (tutorial == null || tutorial.slides == null || tutorial.slides.Length == 0) return;

        Initialize();
        data = tutorial;
        gameObject.SetActive(true);

        if (titleText != null) titleText.text = data.titleFa;
        if (tutorialGameLabel != null) tutorialGameLabel.text = tutorialGameText;
        BuildDots(data.slides.Length);
        ShowSlide(0, false);

        LeanTween.cancel(gameObject);
        LeanTween.cancel(window.gameObject);
        canvasGroup.alpha = 0f;
        window.localScale = Vector3.one * 0.85f;
        LeanTween.alphaCanvas(canvasGroup, 1f, 0.2f).setEaseOutCubic();
        LeanTween.scale(window, Vector3.one, 0.25f).setEaseOutBack();
        PlaySound("PanelOpen");
    }

    public void Close()
    {
        if (!gameObject.activeSelf) return;

        LeanTween.cancel(gameObject);
        LeanTween.cancel(window.gameObject);
        LeanTween.alphaCanvas(canvasGroup, 0f, 0.15f).setEaseInCubic()
            .setOnComplete(() => gameObject.SetActive(false));
        PlaySound("PanelClose");
    }

    public void Next() => ShowSlide(currentSlide + 1, true);

    public void Previous() => ShowSlide(currentSlide - 1, true);

    private void Initialize()
    {
        if (isInitialized) return;
        isInitialized = true;

        if (nextButton != null) nextButton.onClick.AddListener(Next);
        if (previousButton != null) previousButton.onClick.AddListener(Previous);
        if (tutorialGameButton != null) tutorialGameButton.onClick.AddListener(OnTutorialGameClicked);
        if (dotTemplate != null) dotTemplate.gameObject.SetActive(false);

        foreach (Button button in closeButtons)
        {
            if (button != null) button.onClick.AddListener(Close);
        }
    }

    private void BuildDots(int count)
    {
        while (dots.Count < count)
        {
            Image dot = Instantiate(dotTemplate, dotsParent);
            int index = dots.Count;
            Button button = dot.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(() => ShowSlide(index, true));
            dots.Add(dot);
        }

        for (int i = 0; i < dots.Count; i++)
        {
            dots[i].gameObject.SetActive(i < count);
        }

        dotsParent.gameObject.SetActive(count > 1);
    }

    private void ShowSlide(int index, bool animate)
    {
        int count = data.slides.Length;
        if (index < 0 || index >= count) return;
        if (animate && index == currentSlide) return;

        currentSlide = index;
        ModeTutorialData.Slide slide = data.slides[index];

        slideImage.sprite = slide.image;
        slideImage.gameObject.SetActive(slide.image != null);
        slideText.text = slide.text;

        for (int i = 0; i < count; i++)
        {
            bool active = i == index;
            dots[i].color = active ? activeDotColor : inactiveDotColor;
            dots[i].transform.localScale = Vector3.one * (active ? activeDotScale : 1f);
        }

        if (nextButton != null) nextButton.interactable = index < count - 1;
        if (previousButton != null) previousButton.interactable = index > 0;

        if (animate && slideGroup != null)
        {
            LeanTween.cancel(slideGroup.gameObject);
            slideGroup.alpha = 0f;
            LeanTween.alphaCanvas(slideGroup, 1f, 0.2f).setEaseOutCubic();
            PlaySound("Swipe");
        }
        else if (slideGroup != null)
        {
            slideGroup.alpha = 1f;
        }
    }

    private void OnTutorialGameClicked()
    {
        if (data != null && ModeTutorialLaunch.HasTutorial(data.modeName))
        {
            ModeTutorialLaunch.Start(data.modeName);
            return;
        }

        if (tutorialGameLabel == null) return;

        tutorialGameLabel.text = comingSoonText;
        LeanTween.delayedCall(gameObject, 1.5f, () => tutorialGameLabel.text = tutorialGameText);
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    // Needed so the drag is delivered here and not to the scroll view underneath.
    public void OnDrag(PointerEventData eventData) { }

    public void OnEndDrag(PointerEventData eventData)
    {
        float deltaX = eventData.position.x - eventData.pressPosition.x;
        if (Mathf.Abs(deltaX) < swipeThreshold) return;

        if (deltaX > 0f) Next();
        else Previous();
    }

    private void OnDisable()
    {
        LeanTween.cancel(gameObject);
        if (slideGroup != null) LeanTween.cancel(slideGroup.gameObject);
    }

    private static void PlaySound(string soundName)
    {
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlaySound(soundName);
    }
}

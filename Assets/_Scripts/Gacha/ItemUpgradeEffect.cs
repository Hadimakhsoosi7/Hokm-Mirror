using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Lives on ItemUpgradeEffect (scene instance). Plays the "level N to N+1" celebration after a committed upgrade.</summary>
public sealed class ItemUpgradeEffect : MonoBehaviour
{
    private const float ReadTime = .35f;

    [SerializeField] private Animator animator;
    [SerializeField] private string stateName = "ItemUpgradeAnimation";
    [SerializeField] private Image itemImage;
    [SerializeField] private Image cardFrame;
    [SerializeField] private PalaceCardArt cardArt;
    [Tooltip("Alternative subject images in the prefab that must stay hidden.")]
    [SerializeField] private GameObject[] hiddenSubjects;
    [SerializeField] private TMP_Text itemNameLabel, previousLevelLabel, newLevelLabel, cardsLabel;
    [Tooltip("Bar animated by the clip (full -> empty). The cards text follows its value.")]
    [SerializeField] private Slider cardsSlider;
    [Tooltip("Full-screen button to finish the current animation or close the completed effect.")]
    [SerializeField] private Button closeButton;

    private Action closed;
    private int spent, left, nextCost = -1; // nextCost: -1 unknown, 0 max level
    private bool counting, wasFull, drained;
    private bool skipRequested, canClose;

    public void SetNextCost(int cost) { nextCost = cost; }

    public void Play(string itemName, Sprite sprite, string rarity, int fromLevel, int toLevel, int cardsSpent,
        int cardsLeft, Action onClosed)
    {
        spent = cardsSpent; left = cardsLeft; nextCost = -1;
        counting = true; wasFull = drained = false;
        if (!cardsSlider && cardsLabel) cardsSlider = cardsLabel.GetComponentInParent<Slider>(true);
        GachaText.DetachLocalization(itemNameLabel, cardsLabel);
        cardFrame.sprite = cardArt.ForRarity(rarity);
        foreach (var go in hiddenSubjects) if (go) go.SetActive(false);
        if (itemImage)
        {
            itemImage.gameObject.SetActive(true);
            itemImage.sprite = sprite; itemImage.enabled = sprite; itemImage.preserveAspect = true;
        }
        if (itemNameLabel) itemNameLabel.text = itemName;
        if (cardsLabel) cardsLabel.text = spent + "/" + spent;
        PlayEffect(fromLevel, toLevel, onClosed);
    }

    public void PlayLevels(int fromLevel, int toLevel, Action onClosed)
    {
        counting = false;
        PlayEffect(fromLevel, toLevel, onClosed);
    }

    private void PlayEffect(int fromLevel, int toLevel, Action onClosed)
    {
        closed = onClosed;
        skipRequested = canClose = false;
        StopAllCoroutines();
        GachaText.DetachLocalization(previousLevelLabel, newLevelLabel);
        if (previousLevelLabel) previousLevelLabel.text = fromLevel == 0 ? "قصر قفل بود" : "سطح " + fromLevel;
        if (newLevelLabel) newLevelLabel.text = "سطح " + toLevel;
        if (closeButton)
        {
            closeButton.gameObject.SetActive(true);
            closeButton.transform.SetAsLastSibling();
            closeButton.interactable = true;
            closeButton.onClick = new Button.ButtonClickedEvent();
            closeButton.onClick.AddListener(Advance);
        }
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (animator)
        {
            int stateHash = Animator.StringToHash("Base Layer." + stateName);
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.speed = 1f;
            animator.Rebind();
            animator.Play(stateHash, 0, 0f);
            animator.Update(0f);
            var state = animator.GetCurrentAnimatorStateInfo(0);
            while (!skipRequested && state.fullPathHash == stateHash && state.normalizedTime < 1f)
            {
                yield return null;
                state = animator.GetCurrentAnimatorStateInfo(0);
            }
            if (skipRequested)
            {
                // Hold the final pose until a separate tap dismisses the effect.
                animator.Play(stateHash, 0, 1f);
                animator.Update(0f);
                animator.speed = 0f;
                drained = true;
            }
        }
        if (closeButton) closeButton.interactable = false;
        if (skipRequested) yield return null;
        else yield return new WaitForSecondsRealtime(ReadTime);
        canClose = true;
        if (closeButton) closeButton.interactable = true;
        else Close();
    }

    private void Advance()
    {
        if (!closeButton.interactable) return;
        closeButton.interactable = false;
        if (canClose) Close();
        else
        {
            UIAudioManager.SuppressAutomaticFeedback();
            skipRequested = true;
        }
    }

    // Runs after the Animator wrote the bar value this frame: spent/spent counts down to 0/spent
    // while the bar drains, then switches to "left/next level requirement".
    private void LateUpdate()
    {
        if (!counting || !cardsLabel) return;
        if (!drained && cardsSlider)
        {
            float v = Mathf.Clamp01(cardsSlider.normalizedValue);
            if (v >= .99f) wasFull = true;
            if (wasFull && v <= .001f) drained = true;
            else { cardsLabel.text = Mathf.CeilToInt(v * spent) + "/" + spent; return; }
        }
        if (!cardsSlider) drained = true;
        if (nextCost < 0) { cardsLabel.text = "0/" + spent; return; } // next quote not back yet
        cardsLabel.text = nextCost == 0 ? left.ToString() : left + "/" + nextCost;
        counting = false;
    }

    public void Close()
    {
        counting = false;
        if (animator) animator.speed = 1f;
        StopAllCoroutines();
        gameObject.SetActive(false);
        var callback = closed; closed = null;
        callback?.Invoke();
    }
}

using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Lives on ItemUpgradeEffect (scene instance). Plays the "level N to N+1" celebration after a committed upgrade.</summary>
public sealed class ItemUpgradeEffect : MonoBehaviour
{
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
    [Tooltip("Full-screen tap-to-close button, enabled when the animation ends.")]
    [SerializeField] private Button closeButton;

    private Action closed;
    private int spent, left, nextCost = -1; // nextCost: -1 unknown, 0 max level
    private bool counting, wasFull, drained;

    public void SetNextCost(int cost) { nextCost = cost; }

    public void Play(string itemName, Sprite sprite, string rarity, int fromLevel, int toLevel, int cardsSpent,
        int cardsLeft, Action onClosed)
    {
        closed = onClosed;
        spent = cardsSpent; left = cardsLeft; nextCost = -1;
        counting = true; wasFull = drained = false;
        if (!cardsSlider && cardsLabel) cardsSlider = cardsLabel.GetComponentInParent<Slider>(true);
        StopAllCoroutines();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        GachaText.DetachLocalization(itemNameLabel, previousLevelLabel, newLevelLabel, cardsLabel);
        cardFrame.sprite = cardArt.ForRarity(rarity);
        foreach (var go in hiddenSubjects) if (go) go.SetActive(false);
        if (itemImage)
        {
            itemImage.gameObject.SetActive(true);
            itemImage.sprite = sprite; itemImage.enabled = sprite; itemImage.preserveAspect = true;
        }
        if (itemNameLabel) itemNameLabel.text = itemName;
        if (previousLevelLabel) previousLevelLabel.text = "سطح " + fromLevel;
        if (newLevelLabel) newLevelLabel.text = "سطح " + toLevel;
        if (cardsLabel) cardsLabel.text = spent + "/" + spent;
        if (closeButton)
        {
            closeButton.gameObject.SetActive(false);
            closeButton.onClick = new Button.ButtonClickedEvent();
            closeButton.onClick.AddListener(Close);
        }
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        float length = 0;
        if (animator)
        {
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.Rebind();
            animator.Play(stateName, 0, 0);
            yield return null;
            length = animator.GetCurrentAnimatorStateInfo(0).length;
        }
        yield return new WaitForSecondsRealtime(Mathf.Max(.5f, length));
        if (closeButton) closeButton.gameObject.SetActive(true);
        else Close();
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
        StopAllCoroutines();
        gameObject.SetActive(false);
        var callback = closed; closed = null;
        callback?.Invoke();
    }
}

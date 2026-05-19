using UnityEngine;
using TMPro;

[ExecuteAlways] // Allows the script to run in the Scene view without Play Mode
[RequireComponent(typeof(TextMeshProUGUI))]
public class GoldenPlayerName : MonoBehaviour
{
    public bool isGoldenPlayer;
    public RectTransform reflectionObject;

    [Header("Color Settings")]
    public Color normalColor = Color.white;
    public VertexGradient goldenGradient;

    [Header("Animation Settings")]
    public float animationDuration = 1f;
    public float repeatInterval = 5f;

    private TextMeshProUGUI textComponent;
    private float animationTimer;

    void Awake()
    {
        textComponent = GetComponent<TextMeshProUGUI>();
    }

    // This runs whenever you change a value in the Inspector
    private void OnValidate()
    {
        if (textComponent == null) textComponent = GetComponent<TextMeshProUGUI>();
        UpdatePlayerState();
    }

    void Update()
    {
        if (!isGoldenPlayer || reflectionObject == null) return;

        // Logic for the repeating animation loop
        animationTimer += Time.deltaTime;

        // The total cycle is Duration + Wait Interval
        float totalCycleTime = animationDuration + repeatInterval;

        if (animationTimer <= animationDuration)
        {
            // Calculate progress (0 to 1)
            float t = animationTimer / animationDuration;

            float rightX = textComponent.rectTransform.rect.xMax;
            float leftX = textComponent.rectTransform.rect.xMin;

            float currentX = Mathf.Lerp(rightX, leftX, t);
            reflectionObject.localPosition = new Vector3(currentX, reflectionObject.localPosition.y, reflectionObject.localPosition.z);

            // Ensure object is visible during animation
            if (!reflectionObject.gameObject.activeSelf) reflectionObject.gameObject.SetActive(true);
        }
        else if (animationTimer < totalCycleTime)
        {
            // Waiting period: Hide reflection or keep it at the end
            if (reflectionObject.gameObject.activeSelf) reflectionObject.gameObject.SetActive(false);
        }
        else
        {
            // Reset timer to start the loop over
            animationTimer = 0;
        }
    }

    public void SetGoldenStatus(bool status)
    {
        isGoldenPlayer = status;
        UpdatePlayerState();
    }

    private void UpdatePlayerState()
    {
        if (textComponent == null) return;

        if (isGoldenPlayer)
        {
            textComponent.enableVertexGradient = true;
            textComponent.colorGradient = goldenGradient;

            // Reset timer so animation starts from the beginning when enabled
            animationTimer = 0;
        }
        else
        {
            textComponent.enableVertexGradient = false;
            textComponent.color = normalColor;

            if (reflectionObject != null)
            {
                reflectionObject.gameObject.SetActive(false);
            }
        }
    }
}

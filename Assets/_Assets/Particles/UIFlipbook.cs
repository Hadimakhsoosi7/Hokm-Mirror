using UnityEngine;
using UnityEngine.UI;

public class UIFlipbook : MonoBehaviour
{
    [Header("Flipbook Settings")]
    public Sprite[] frames;
    public float fps = 10f;
    public bool playOnEnable = true;

    [Tooltip("Restart the animation after the last frame when Don't Destroy is enabled.")]
    public bool loop = false;

    [InspectorName("Don't Destroy")]
    [Tooltip("Keep the object active on the last frame when playback ends. Otherwise, deactivate it after the hide delay.")]
    public bool dontDestroy = false;
    public float delayBeforeHide = 0.5f;


    [Header("Color Transition")]
    public bool enableColorTransition = false;

    [Tooltip("Frame index where color transition begins")]
    public int colorTransitionStartFrame = 5;

    [Tooltip("How long the color transition takes")]
    public float colorTransitionDuration = 0.5f;

    public Color targetColor = Color.white;



    private Image img;

    private int index = 0;
    private float timer = 0f;

    private bool playing = false;


    // Hide delay
    private bool waitingToHide = false;
    private float hideTimer = 0f;


    // Color transition variables
    private bool colorTransitionStarted = false;
    private float colorTimer = 0f;
    private Color startingColor;



    void Awake()
    {
        img = GetComponent<Image>();
    }



    void OnEnable()
    {
        if (playOnEnable)
            PlayFromStart();
    }



    public void PlayFromStart()
    {
        if (frames == null || frames.Length == 0 || img == null)
            return;


        // Reset animation
        index = 0;
        timer = 0f;
        playing = true;


        // Reset hide state
        waitingToHide = false;
        hideTimer = 0f;


        // Reset color transition
        colorTransitionStarted = false;
        colorTimer = 0f;


        // Always start from original white color
        img.color = Color.white;

        startingColor = img.color;


        // Force first frame
        img.sprite = frames[0];


        // Make sure Image is visible
        img.enabled = true;
    }




    void Update()
    {
        // Waiting before disabling
        if (waitingToHide)
        {
            hideTimer += Time.deltaTime;


            if (hideTimer >= delayBeforeHide)
            {
                waitingToHide = false;
                gameObject.SetActive(false);
            }

            return;
        }



        if (!playing || frames == null || frames.Length == 0)
            return;



        // Frame timing
        timer += Time.deltaTime;



        if (timer >= 1f / fps)
        {
            timer = 0f;

            index++;



            if (index >= frames.Length)
            {
                if (loop && dontDestroy)
                {
                    PlayFromStart();
                    return;
                }

                index = frames.Length - 1;

                img.sprite = frames[index];

                playing = false;


                waitingToHide = !dontDestroy;
                hideTimer = 0f;
            }
            else
            {
                img.sprite = frames[index];
            }
        }



        // Always update color transition
        HandleColorTransition();
    }





    void HandleColorTransition()
    {
        if (!enableColorTransition)
            return;


        if (index < colorTransitionStartFrame)
            return;



        if (!colorTransitionStarted)
        {
            colorTransitionStarted = true;

            colorTimer = 0f;

            startingColor = img.color;
        }



        colorTimer += Time.deltaTime;



        float t;


        if (colorTransitionDuration <= 0)
        {
            t = 1f;
        }
        else
        {
            t = Mathf.Clamp01(
                colorTimer / colorTransitionDuration
            );
        }



        img.color = Color.Lerp(
            startingColor,
            targetColor,
            t
        );
    }
}
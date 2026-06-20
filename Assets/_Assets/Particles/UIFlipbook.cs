using UnityEngine;
using UnityEngine.UI;

public class UIFlipbook : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 10f;
    public bool playOnEnable = true;

    private Image img;
    private int index = 0;
    private float timer = 0f;
    private bool playing = false;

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

        index = 0;
        timer = 0f;
        playing = true;
        img.sprite = frames[0];
    }

    void Update()
    {
        if (!playing || frames == null || frames.Length == 0)
            return;

        timer += Time.deltaTime;

        if (timer >= 1f / fps)
        {
            timer = 0f;
            index++;

            if (index >= frames.Length)
            {
                index = frames.Length - 1;
                img.sprite = frames[index];
                playing = false; 

                LeanTween.delayedCall(gameObject, 0.5f, () =>
                {
                    if (gameObject != null) gameObject.SetActive(false);
                });

                return;
            }

            img.sprite = frames[index];
        }
    }
}
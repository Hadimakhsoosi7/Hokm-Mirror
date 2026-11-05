using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Plays a looping sprite sequence on an Image.</summary>
    [RequireComponent(typeof(Image))]
    public class PalaceFlipbook : MonoBehaviour
    {
        Image image;
        Sprite[] frames;
        float fps;
        float time;
        int shown = -1;

        public void Play(Sprite[] sprites, float framesPerSecond)
        {
            image = GetComponent<Image>();
            frames = sprites;
            fps = framesPerSecond;
            // Random start so identical items don't animate in lockstep.
            time = frames != null && frames.Length > 0 ? Random.value * frames.Length / fps : 0f;
        }

        void Update()
        {
            if (frames == null || frames.Length == 0) return;
            time += Time.deltaTime;
            int f = (int)(time * fps) % frames.Length;
            if (f == shown) return;
            shown = f;
            image.sprite = frames[f];
        }
    }
}

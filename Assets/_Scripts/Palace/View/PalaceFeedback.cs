using UnityEngine;


namespace AvrinGames.Palace
{
    /// <summary>Sounds, haptics and dust puffs in one place, so they're easy to tune or replace.</summary>
    public class PalaceFeedback : MonoBehaviour
    {
        /// <summary>Connect this to the game's sound setting.</summary>
        public static bool SoundEnabled = true;

        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip liftClip, dropClip, tickClip, errorClip, flipClip;
        [SerializeField] RectTransform fxLayer;
        [SerializeField] Sprite puffSprite;
        [SerializeField] int puffCount = 9;
        [SerializeField] Color puffColor = new Color(0.93f, 0.85f, 0.7f, 0.75f);

        PalaceLandingDust dust;

        void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (!SoundEnabled || clip == null || audioSource == null) return;
            audioSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            audioSource.PlayOneShot(clip, volume);
        }

        public void Lift() { Play(liftClip); PalaceHaptics.Vibrate(18); }
        public void Tick() { Play(tickClip, 0.6f); PalaceHaptics.Vibrate(4); }
        public void Error() { Play(errorClip); PalaceHaptics.Vibrate(60); }
        public void UiTap() { Play(tickClip, 0.8f, 0.02f); PalaceHaptics.Vibrate(8); }
        public void Flip() { Play(flipClip); PalaceHaptics.Vibrate(10); }

        /// <summary>Thud, vibration and a ring of dust along the footprint's bottom edge (room pixels).</summary>
        public void Drop(Rect footprint)
        {
            Play(dropClip);
            PalaceHaptics.Vibrate(25);
            if (!fxLayer || !puffSprite || puffCount <= 0) return;
            if (!dust) dust = fxLayer.gameObject.AddComponent<PalaceLandingDust>();
            dust.Burst(footprint, puffSprite, puffColor, puffCount);
        }
    }
}

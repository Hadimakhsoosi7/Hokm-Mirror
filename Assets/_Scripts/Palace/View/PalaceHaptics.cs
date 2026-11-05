using UnityEngine;

namespace AvrinGames.Palace
{
    /// <summary>Short phone vibrations. Handheld.Vibrate alone is too long for per-cell ticks.</summary>
    public static class PalaceHaptics
    {
        public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaClass effectClass;
        static int sdk;
        static bool initialized;

        static void Init()
        {
            if (initialized) return;
            initialized = true;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                sdk = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (sdk >= 26) effectClass = new AndroidJavaClass("android.os.VibrationEffect");
        }
#endif

        public static void Vibrate(long milliseconds)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Init();
                if (vibrator == null) return;
                if (effectClass != null)
                {
                    using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, -1))
                        vibrator.Call("vibrate", effect);
                }
                else vibrator.Call("vibrate", milliseconds);
            }
            catch (System.Exception)
            {
                Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (milliseconds >= 15) Handheld.Vibrate();
#endif
        }
    }
}

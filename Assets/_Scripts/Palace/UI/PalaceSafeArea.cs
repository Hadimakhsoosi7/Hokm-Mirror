using UnityEngine;

namespace AvrinGames.Palace
{
    /// <summary>Keeps this full-screen rect inside the device safe area (notches, gesture bars).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class PalaceSafeArea : MonoBehaviour
    {
        Rect applied;

        void OnEnable() => Apply();
        void Update() { if (Screen.safeArea != applied) Apply(); }

        void Apply()
        {
            applied = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(applied.xMin / Screen.width, applied.yMin / Screen.height);
            rt.anchorMax = new Vector2(applied.xMax / Screen.width, applied.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}

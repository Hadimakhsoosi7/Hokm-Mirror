using UnityEngine;

namespace AZKit.MobileKeyboardRaiser
{
    public class KeyboardHeightDetector : MonoBehaviour
    {
        /// <summary>
        /// Called when the keyboard height changes.
        /// </summary>
        /// <param name="heightRatio">
        /// The height of the keyboard as a ratio of the screen height (0 to 1).
        /// </param>
        public delegate void KeyboardHeightChangedDelegate(float heightRatio);
        public event KeyboardHeightChangedDelegate OnKeyboardHeightChanged;
        private int _lastKeyboardHeight = 0;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject decorView;
    private AndroidJavaObject rect;
    
    void InitAndroidKeyboard()
    {
        using (AndroidJavaClass unityPlayerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        {
            var activity = unityPlayerClass.GetStatic<AndroidJavaObject>("currentActivity");
            AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow");
            decorView = window.Call<AndroidJavaObject>("getDecorView");
        }
        rect = new AndroidJavaObject("android.graphics.Rect");
    }
#endif

        private bool IsKeyboardVisible()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
        return decorView != null;
#else
            return TouchScreenKeyboard.visible;
#endif
        }

        private int GetKeyboardHeight()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (decorView != null)
        {
            decorView.Call("getWindowVisibleDisplayFrame", rect);
            return Screen.height - rect.Call<int>("height");
        }
        return 0;
#else
            return (int)TouchScreenKeyboard.area.height;
#endif
        }

        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
    InitAndroidKeyboard();
#endif
        }

        void Update()
        {
            var screenHeight = Screen.height;
            if (IsKeyboardVisible())
            {
                var keyboardHeight = GetKeyboardHeight();
                if (keyboardHeight == _lastKeyboardHeight)
                {
                    return;
                }
                _lastKeyboardHeight = keyboardHeight;
                var heightRatio = (float)keyboardHeight / screenHeight;
                OnKeyboardHeightChanged?.Invoke(heightRatio);
            } else if (_lastKeyboardHeight != 0)
            {
                _lastKeyboardHeight = 0;
                OnKeyboardHeightChanged?.Invoke(0f);
            }
        }
    }
}
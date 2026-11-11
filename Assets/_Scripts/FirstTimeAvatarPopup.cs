using UnityEngine;

public class FirstTimeAvatarPopup : MonoBehaviour
{
    [SerializeField] private GameObject avatarPanel;

    void Start()
    {
        if (PlayerPrefs.GetInt(PrefsKeys.HasShownFirstAvatar, 0) == 0)
        {
            if (avatarPanel != null)
            {
                AutoPanelAnimator.OpenPopup(avatarPanel);
            }

            PlayerPrefs.SetInt(PrefsKeys.HasShownFirstAvatar, 1);
            PlayerPrefs.Save();
        }
    }
}
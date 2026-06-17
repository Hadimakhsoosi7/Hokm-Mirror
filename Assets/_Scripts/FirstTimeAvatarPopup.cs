using UnityEngine;

public class FirstTimeAvatarPopup : MonoBehaviour
{
    [SerializeField] private GameObject avatarPanel;

    void Start()
    {
        if (PlayerPrefs.GetInt("HasShownFirstAvatar_Simple", 0) == 0)
        {
            if (avatarPanel != null)
            {
                avatarPanel.SetActive(true);
            }

            PlayerPrefs.SetInt("HasShownFirstAvatar_Simple", 1);
            PlayerPrefs.Save();
        }
    }
}
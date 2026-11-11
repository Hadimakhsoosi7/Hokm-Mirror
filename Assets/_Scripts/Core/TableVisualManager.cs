using UnityEngine;
using UnityEngine.UI;

public class TableVisualManager : MonoBehaviour
{
    [Header("Table Background Component")]
    [SerializeField] private Image tableBackgroundImage;

    void Start()
    {
        if (MatchmakingManager.CurrentMode != null)
        {
            if (MatchmakingManager.CurrentMode.tableBackgroundSprite != null)
            {
                tableBackgroundImage.sprite = MatchmakingManager.CurrentMode.tableBackgroundSprite;
                //GameLog.Log($"[TableManager] Table background updated for mode: {MatchmakingManager.CurrentMode.modeName}");
            }
            else
            {
                //GameLog.LogWarning("[TableManager] No table sprite assigned for this game mode!");
            }
        }
    }
}
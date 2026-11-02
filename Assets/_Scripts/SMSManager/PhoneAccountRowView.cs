using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PhoneAccountRowView : MonoBehaviour
{
    public Button SelectButton;
    public TMP_Text PlayerName;
    public TMP_Text UniqueId;
    public TMP_Text Level;
    public TMP_Text Trophy;
    public GameObject CurrentAccountBadge;

    public void SetData(string playerName, string uniqueId, int level, int trophy, bool current)
    {
        PlayerName.text = playerName;
        UniqueId.text = "#" + uniqueId;
        Level.text = level.ToString();
        Trophy.text = trophy.ToString();
        if (CurrentAccountBadge != null) CurrentAccountBadge.SetActive(current);
        SelectButton.interactable = !current;
    }
}

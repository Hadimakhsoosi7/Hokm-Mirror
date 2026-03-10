using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Tetra;

public class LeaderboardRowUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI deltaText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selfColor = new Color(1f, 0.9f, 0.5f, 0.3f);

    public void Setup(LeaderboardRow row)
    {
        rankText.text = row.Rank.ToString();
        nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "Unknown" : row.Nickname;
        scoreText.text = row.Score.ToString("N0");

        if (row.Delta > 0)
        {
            deltaText.text = $"▲{row.Delta}";
            deltaText.color = Color.green;
        }
        else if (row.Delta < 0)
        {
            deltaText.text = $"▼{Mathf.Abs(row.Delta)}";
            deltaText.color = Color.red;
        }
        else
        {
            deltaText.text = "—";
            deltaText.color = Color.gray;
        }

        // هایلایت ردیف خود بازیکن
        if (backgroundImage != null)
        {
            bool isSelf = row.AccountId == TetraServer.AccountId;
            backgroundImage.color = isSelf ? selfColor : normalColor;
        }

        // TODO: آواتار از AvatarFlexData
    }
}

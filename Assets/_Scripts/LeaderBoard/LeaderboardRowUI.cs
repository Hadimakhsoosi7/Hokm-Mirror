using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;

public class LeaderboardRowUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image backgroundImage;

    [Header("Rank Sprites (1-3)")]
    [SerializeField] private Sprite rank1Sprite;
    [SerializeField] private Sprite rank2Sprite;
    [SerializeField] private Sprite rank3Sprite;

    [Header("Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color highlightColor = Color.yellow;

    public void Setup(TetraServer.Leaderboard.Result.Row row, bool isCurrentPlayer)
    {
        // رتبه
        if (row.Rank <= 3 && GetRankSprite(row.Rank) != null)
        {
            rankText.text = "";
            // اگه می‌خوای از Sprite استفاده کنی، یه Image اضافه کن
        }
        else
        {
            rankText.text = row.Rank.ToString();
        }

        // نام
        nameText.text = row.Info?.Nickname ?? "Unknown";

        // امتیاز
        scoreText.text = row.Score.ToString("N0");

        // هایلایت بازیکن فعلی
        if (backgroundImage != null)
            backgroundImage.color = isCurrentPlayer ? highlightColor : normalColor;

        // آواتار (اگه داری)
        if (avatarImage != null && row.Info != null)
        {
            // اینجا باید آواتار رو لود کنی
            // مثلاً: LoadAvatar(row.Info.Avatar);
        }
    }

    private Sprite GetRankSprite(int rank)
    {
        return rank switch
        {
            1 => rank1Sprite,
            2 => rank2Sprite,
            3 => rank3Sprite,
            _ => null
        };
    }
}

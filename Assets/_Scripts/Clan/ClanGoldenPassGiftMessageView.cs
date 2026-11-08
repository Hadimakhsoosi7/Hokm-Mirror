using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Clans
{
    // Lives on the designer-owned golden pass gift chat message prefab.
    public sealed class ClanGoldenPassGiftMessageView : MonoBehaviour
    {
        public const string ResourceName = "HokmClanGoldenPassGiftMessage";

        public TMP_Text RewardAmount;
        public Button ClaimButton;
        public TMP_Text ClaimLabel;
        [Tooltip("{0} is replaced by the coin amount sent by the server.")]
        public string RewardAmountFormat = "x {0}";

        public void Bind(int rewardCoins, string claimLabel, bool canClaim, Action<Vector3> onClaim)
        {
            if (RewardAmount != null)
                RewardAmount.text = string.Format(CultureInfo.InvariantCulture, RewardAmountFormat, rewardCoins.ToString("N0", CultureInfo.InvariantCulture));
            if (ClaimLabel != null)
                ClaimLabel.text = claimLabel;
            if (ClaimButton == null) return;

            ClaimButton.onClick.RemoveAllListeners();
            ClaimButton.interactable = canClaim;
            if (canClaim && onClaim != null)
                ClaimButton.onClick.AddListener(() => onClaim(ClaimButton.transform.position));
        }
    }
}
